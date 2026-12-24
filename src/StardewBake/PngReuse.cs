using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace StardewBake;

// The decoder only sees source bytes. Patches, texture uploads and texture ownership stay downstream.
internal static class PngReuse
{
    private static MethodInfo raw;
    private static ConstructorInfo ctor;
    private static int thread, capacity;
    private static string root, owner;
    private static bool enabled, loading;
    private static Action<string, LogLevel> log;
    private static LogLevel statsLevel;
    private static Func<bool> inMultiplayer;
    private static PixelCache window;
    private static BakeStore store;
    internal static BakeStore Store => store;
    private static IReadOnlyDictionary<MethodBase, byte[]> patchState;
    private static byte[] approvedState;
    internal static PixelCache Current => window;
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    private static bool OnThread => Environment.CurrentManagedThreadId == thread;

    private sealed class Pending
    {
        public PixelCache Scope;
        public PixelCache.Item Item;
        public FileStream File;
        public FileInfo Source; // set when a new decode should be baked
        public bool Hit;
    }

    // This exact postfix reads sidecar data and must see a private unmodified copy on every request.
    private static bool Known(Patch p) => p.PatchMethod.Name == "LoadRawImageData"
        && p.PatchMethod.DeclaringType?.FullName == "PyTKLite.PyTKLiteMod"
        && p.PatchMethod.Module.ModuleVersionId == new Guid("ae1bf380-4d1b-4953-87ed-4d730ae84297")
        && p.priority < Priority.First && p.before.Length == 0;

    private static bool UnsafeHooks()
    {
        var p = Harmony.GetPatchInfo(raw);
        return p != null && (p.Prefixes.Concat(p.Transpilers).Concat(p.Finalizers).Any(v => v.owner != owner)
            || p.Postfixes.Any(v => v.owner != owner && !Known(v)));
    }

    // Harmony replaces this array whenever a method's patches change, so an unchanged reference needs no recheck.
    private static bool HooksChanged()
    {
        if (patchState == null)
            return UnsafeHooks();
        byte[] state;
        lock (patchState) // the same lock Harmony takes
            patchState.TryGetValue(raw, out state);
        if (state == null)
            return UnsafeHooks();
        if (ReferenceEquals(state, approvedState))
            return false;
        if (UnsafeHooks())
            return true;
        approvedState = state;
        return false;
    }

    internal static bool Supported() => OperatingSystem.IsWindows() && Environment.Is64BitProcess
        && typeof(IMod).Module.ModuleVersionId == new Guid("07a5e7ba-5adb-4f2a-b922-d8b3ece36591")
        && typeof(Game1).Module.ModuleVersionId == new Guid("aa1f513a-94f0-4ef6-a35f-2d5b4a3721bf")
        && typeof(Color).Module.ModuleVersionId == new Guid("af03ff27-8004-4ec3-9394-92bbc1e4274f");

    internal static void Install(Harmony harmony, string mods, ModConfig config,
        Func<bool> multiplayer, Action<string, LogLevel> write)
    {
        if (!Supported() || !config.Valid || !config.Enabled)
            throw new InvalidOperationException("Unsupported game build or disabled configuration.");
        owner = harmony.Id;
        thread = Environment.CurrentManagedThreadId;
        log = write;
        statsLevel = config.LogStats ? LogLevel.Info : LogLevel.Trace;
        inMultiplayer = multiplayer;
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(mods)) + Path.DirectorySeparatorChar;
        capacity = config.CacheSizeMiB * 1024 * 1024;
        var smapi = typeof(IMod).Assembly;
        raw = AccessTools.DeclaredMethod(smapi.GetType("StardewModdingAPI.Framework.ContentManagers.ModContentManager", true),
            "LoadRawImageData", new[] { typeof(FileInfo), typeof(bool) });
        ctor = AccessTools.Constructor(smapi.GetType("StardewModdingAPI.Framework.Content.RawTextureData", true),
            new[] { typeof(int), typeof(int), typeof(Color[]) });
        var mode = AccessTools.DeclaredMethod(typeof(Game1), "set_gameMode", new[] { typeof(byte) });
        var world = AccessTools.DeclaredMethod(typeof(Game1), "loadForNewGame", new[] { typeof(bool) });
        if (ctor == null || raw?.ReturnType != typeof(IRawTextureData) || raw.IsStatic ||
            mode?.ReturnType != typeof(void) || world?.ReturnType != typeof(void) || UnsafeHooks())
            throw new InvalidOperationException("Unexpected loader signature or conflicting decoder patch.");

        HarmonyMethod Hook(string method) => new(typeof(PngReuse), method);
        var first = Hook(nameof(Completed));
        first.priority = Priority.First;
        first.before = Harmony.GetPatchInfo(raw)?.Postfixes.Where(Known).Select(v => v.owner).Distinct().ToArray()
            ?? Array.Empty<string>();
        // Only enable after all patches are installed. An incomplete installation is inert.
        harmony.Patch(mode, postfix: Hook(nameof(ModeChanged)));
        harmony.Patch(world, prefix: Hook(nameof(BeginWorld)), finalizer: Hook(nameof(EndWorld)));
        harmony.Patch(raw, prefix: Hook(nameof(Read)), postfix: first, finalizer: Hook(nameof(Cleanup)));
        approvedState = null;
        patchState = AccessTools.Field(typeof(Harmony).Assembly.GetType("HarmonyLib.HarmonySharedState"), "state")
            ?.GetValue(null) as Dictionary<MethodBase, byte[]>;
        enabled = true;
        if (config.EnableStartup)
            Start("startup");
    }

    // Optional. Any storage failure returns to the in-memory cache for the rest of the session.
    internal static void UseStore(string folder, bool rebuild)
    {
        CloseStore();
        string environment = string.Join("|", typeof(IMod).Module.ModuleVersionId, typeof(Color).Module.ModuleVersionId,
            raw.DeclaringType.Assembly.GetReferencedAssemblies().First(a => a.Name == "SkiaSharp").Version);
        store = BakeStore.Open(folder, root, environment, rebuild);
    }

    internal static void CloseStore()
    {
        store?.Dispose();
        store = null;
    }

    private static void StoreFailed(Exception ex)
    {
        CloseStore();
        log($"Baked images are off for this session ({ex.GetType().Name}). Using the memory cache.", LogLevel.Warn);
        log(ex.ToString(), LogLevel.Trace);
    }

    internal static void Disable(string reason)
    {
        bool wasActive = enabled;
        enabled = false;
        Reset();
        if (wasActive)
            log("PNG reuse disabled for this session. " + reason, LogLevel.Warn);
    }

    private static void Close()
    {
        if (window is not { } w)
            return;
        window = null;
        int keys = w.Seen.Count;
        w.Clear();
        string baked = "";
        if (store != null)
        {
            try
            {
                store.Flush();
                baked = $" baked={w.Baked} bakedFiles={store.Count} bakedBytes={store.Bytes} damaged={store.Damaged}";
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { StoreFailed(ex); }
        }
        log($"PNG phase={w.Name} paths={keys} requests={w.Requests} hits={w.Hits} misses={w.Misses} "
            + $"changes={w.Changes} evictions={w.Evictions} skipped={w.Skipped} peakBytes={w.Peak}{baked}", statsLevel);
    }

    internal static void Reset()
    {
        if (!OnThread)
            return;
        loading = false;
        Close();
    }

    private static void Start(string phase)
    {
        Close();
        window = new PixelCache(phase, capacity);
    }

    internal static void TitleRendered()
    {
        if (OnThread && window?.Name == "startup")
            Close();
    }

    internal static void CheckTimeout()
    {
        if (OnThread && window is { } w && Environment.TickCount64 - w.Started >= 600_000)
            Reset();
    }

    // A transition to playing without a preceding load never starts a new cache.
    internal static void ModeChanged(byte __0)
    {
        if (!enabled || !OnThread)
            return;
        switch (__0)
        {
            case 6:
                if (!loading)
                    Start("pre");
                loading = true;
                break;
            case 3 when loading:
                loading = false;
                Start("post");
                break;
            default:
                if (__0 != 3 && window?.Name != "startup")
                    Reset();
                break;
        }
    }

    internal static void BeginWorld(out PixelCache __state)
    {
        __state = null;
        if (enabled && OnThread && loading && window?.Name == "pre")
        {
            Start("world");
            __state = window;
        }
    }

    // Overnight updates reload many images, most of all when the season changes. Needs the disk cache, so that
    // the memory cache stays limited to loading. Called at day end and again before saving, because the player
    // can leave the night's menus open for longer than the phase timeout. DayStarted closes the phase.
    internal static void BeginNight()
    {
        if (!OnThread || window?.Name == "night")
            return;
        Reset();
        if (enabled && store != null && !inMultiplayer())
            Start("night");
    }

    internal static void EndWorld(PixelCache __state, Exception __exception)
    {
        if (__state == null || !OnThread)
            return;
        if (__exception != null)
            Reset();
        else if (window == __state)
            Close();
    }

    private static bool Read(FileInfo __0, bool __1, ref IRawTextureData __result, out Pending __state)
    {
        __state = null;
        if (!enabled || !OnThread || window is not { } w || (!__1 && store == null))
            return true;
        try
        {
            string path = __0.FullName;
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return true;
            if (inMultiplayer())
            {
                Reset();
                return true;
            }
            if (store != null && !store.Skips(path))
            {
                if (HooksChanged())
                {
                    Disable("Another mod changed the decoder.");
                    return true;
                }
                try { return ReadBaked(w, path, ref __result, ref __state); }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // Includes missing files. The original decoder still reports those errors.
                    Release(__state);
                    __state = null;
                    if (!File.Exists(path))
                        return true;
                    StoreFailed(ex);
                }
            }
            if (!__1)
                return true;
            if (!w.Seen.TryGetValue(path, out var item))
            {
                if (w.Seen.Count >= PixelCache.MaxKeys)
                {
                    w.Skipped++;
                    return true;
                }
                w.Seen.Add(path, item = new PixelCache.Item());
            }
            item.Count++;
            item.Last = ++w.Requests;
            if (item.Excluded)
            {
                w.Skipped++;
                return true;
            }
            if (HooksChanged())
            {
                Disable("Another mod changed the decoder.");
                return true;
            }

            // On Windows a read-only sharing lease prevents concurrent replacement between
            // hashing the source and the original decoder opening that same path.
            var p = __state = new Pending { Scope = w, Item = item };
            var stream = p.File = File.OpenRead(path);
            Span<byte> signature = stackalloc byte[8];
            if (stream.Read(signature) != 8 || !signature.SequenceEqual(Signature))
            {
                w.Forget(item);
                item.Excluded = true;
                w.Skipped++;
                Release(p);
                return true;
            }
            stream.Position = 0;
            using var sha = SHA256.Create();
            byte[] digest = sha.ComputeHash(stream);
            if (item.Digest != null && !digest.AsSpan().SequenceEqual(item.Digest))
            {
                w.Forget(item);
                w.Changes++;
            }
            item.Digest = digest;
            if (item.Pixels == null)
            {
                w.Misses++;
                return true;
            }
            var pixels = (Color[])item.Pixels.Clone();
            var copy = (IRawTextureData)ctor.Invoke(new object[] { item.Width, item.Height, pixels });
            p.Hit = true;
            w.Hits++;
            __result = copy;
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Release(__state);
            Disable("Read guard failed: " + ex.GetType().Name);
            return true;
        }
    }

    private static bool ReadBaked(PixelCache w, string path, ref IRawTextureData result, ref Pending state)
    {
        w.Requests++;
        if (store.TryRead(path, out int width, out int height, out var pixels))
        {
            result = (IRawTextureData)ctor.Invoke(new object[] { width, height, pixels });
            state = new Pending { Scope = w, Hit = true };
            w.Hits++;
            return false;
        }
        // Hold a read lease so that the recorded size and date describe exactly what gets decoded.
        var p = state = new Pending { Scope = w };
        p.File = File.OpenRead(path);
        Span<byte> signature = stackalloc byte[8];
        if (p.File.Read(signature) != 8 || !signature.SequenceEqual(Signature))
        {
            store.Skip(path);
            w.Skipped++;
            Release(p);
            return true;
        }
        p.Source = new FileInfo(path);
        w.Misses++;
        return true;
    }

    // Capture a copy before PyTK Lite gets the original. Never share caller-owned buffers.
    private static void Completed(Pending __state, IRawTextureData __result)
    {
        if (__state is not { } p)
            return;
        Release(p);
        if (p.Scope != window || p.Hit || (p.Item?.Excluded ?? p.Source == null))
            return;
        try
        {
            if (__result == null || __result.GetType() != ctor.DeclaringType || __result.Width <= 0
                || __result.Height <= 0 || __result.Data.Length != (long)__result.Width * __result.Height)
            {
                Disable("Unexpected raw image layout.");
                return;
            }
            if (p.Source != null)
            {
                if (store == null)
                    return;
                try
                {
                    if (store.Add(p.Source.FullName, p.Source, __result.Width, __result.Height, __result.Data))
                        window.Baked++;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException) { StoreFailed(ex); }
                return;
            }
            p.Item.Width = __result.Width;
            p.Item.Height = __result.Height;
            window.Store(p.Item, __result.Data);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Disable("Cache fill failed: " + ex.GetType().Name);
        }
    }

    private static void Release(Pending p)
    {
        if (p?.File == null)
            return;
        try { p.File.Dispose(); }
        catch (IOException) { Disable("Read lease release failed."); }
        p.File = null;
    }

    // A void finalizer preserves the original exception, including errors from other mods.
    private static void Cleanup(Pending __state, Exception __exception)
    {
        if (__state == null)
            return;
        Release(__state);
        if (__exception != null && __state.Scope == window)
            Reset();
    }
}
