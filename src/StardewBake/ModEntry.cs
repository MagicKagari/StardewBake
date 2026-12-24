using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace StardewBake;

internal sealed class ModConfig
{
    public bool Enabled { get; set; } = true;
    public bool EnableStartup { get; set; } = true;
    public int CacheSizeMiB { get; set; } = 64;
    public bool LogStats { get; set; }
    public bool BakeImages { get; set; }
    public bool RebuildBakedImagesAtNextLaunch { get; set; }
    internal bool Valid => CacheSizeMiB is >= 1 and <= 256;
}

public sealed class ModEntry : Mod
{
    private Func<TitleMenu, bool> titleReady;
    private ModConfig config;

    public override void Entry(IModHelper helper)
    {
        Harmony harmony = null;
        try
        {
            // Don't rewrite existing configuration on every launch or overwrite invalid input.
            config = helper.Data.ReadJsonFile<ModConfig>("config.json");
            if (config == null)
            {
                if (File.Exists(Path.Combine(helper.DirectoryPath, "config.json")))
                    throw new InvalidDataException("Invalid config.json");
                config = new ModConfig();
                helper.WriteConfig(config);
            }
            helper.ConsoleCommands.Add("stardewbake_rebuild", helper.Translation.Get("command.help"), (_, _) => {
                config.RebuildBakedImagesAtNextLaunch = true;
                Helper.WriteConfig(config);
                Monitor.Log(Helper.Translation.Get("command.done"), LogLevel.Info);
            });
            helper.Events.GameLoop.GameLaunched += (_, _) => AddMenu();
            if (!config.Enabled)
            {
                Monitor.Log("Disabled by config. No patches installed.", LogLevel.Info);
                return;
            }
            if (!config.Valid)
            {
                Monitor.Log("Skipped PNG reuse. CacheSizeMiB must be 1 to 256.", LogLevel.Warn);
                return;
            }
            if (!PngReuse.Supported())
            {
                Monitor.Log("Skipped PNG reuse. This game or SMAPI version is not supported yet. The game runs normally without it.", LogLevel.Warn);
                return;
            }

            // Use SMAPI's selected mod directory, including an alternate --mods-path.
            string mods = (string)AccessTools.Property(typeof(Constants), "ModsPath").GetValue(null);
            harmony = new Harmony(ModManifest.UniqueID);
            PngReuse.Install(harmony, mods, config,
                () => Context.IsSplitScreen || Game1.multiplayerMode != Game1.singlePlayer,
                (message, level) => Monitor.Log(message, level));

            if (config.BakeImages)
                OpenStore();

            if (config.EnableStartup)
            {
                titleReady = AccessTools.DeclaredMethod(typeof(TitleMenu), "ShouldAllowInteraction", Type.EmptyTypes)
                    .CreateDelegate<Func<TitleMenu, bool>>();
                helper.Events.Display.Rendered += OnRendered;
            }
            helper.Events.GameLoop.DayStarted += OnDayStarted;
            helper.Events.GameLoop.DayEnding += (_, _) => PngReuse.BeginNight();
            helper.Events.GameLoop.Saving += (_, _) => PngReuse.BeginNight();
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => PngReuse.Reset();
            helper.Events.GameLoop.OneSecondUpdateTicked += (_, _) => PngReuse.CheckTimeout();
            Monitor.Log($"PNG reuse active. CacheSizeMiB={config.CacheSizeMiB} EnableStartup={config.EnableStartup}"
                + (config.BakeImages ? $" BakedImages={PngReuse.Store?.Count.ToString() ?? "unavailable"}" : ""), LogLevel.Info);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            PngReuse.Disable("Initialization failed.");
            PngReuse.CloseStore();
            try { harmony?.UnpatchAll(ModManifest.UniqueID); }
            catch (Exception cleanup) { Monitor.Log("Inactive hook cleanup failed: " + cleanup.GetType().Name, LogLevel.Warn); }
            Monitor.Log($"Skipped PNG reuse ({ex.GetType().Name}). Using SMAPI's decoder.", LogLevel.Warn);
            Monitor.Log(ex.ToString(), LogLevel.Trace);
        }
    }

    private void OpenStore()
    {
        try
        {
            PngReuse.UseStore(Path.Combine(Helper.DirectoryPath, "cache"), config.RebuildBakedImagesAtNextLaunch);
            if (config.RebuildBakedImagesAtNextLaunch)
            {
                config.RebuildBakedImagesAtNextLaunch = false;
                Helper.WriteConfig(config);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            PngReuse.CloseStore();
            Monitor.Log($"Baked images are unavailable ({ex.GetType().Name}). Using the memory cache.", LogLevel.Warn);
            Monitor.Log(ex.ToString(), LogLevel.Trace);
        }
    }

    // Optional settings page. Everything here applies at the next launch.
    private void AddMenu()
    {
        try
        {
            var menu = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (menu == null)
                return;
            menu.Register(ModManifest, () => config = new ModConfig(), () => Helper.WriteConfig(config));
            menu.AddParagraph(ModManifest, () => Helper.Translation.Get("restart"));
            void Toggle(string key, Func<bool> get, Action<bool> set) => menu.AddBoolOption(ModManifest, get, set,
                () => Helper.Translation.Get(key + ".name"), () => Helper.Translation.Get(key + ".tooltip"));
            Toggle("enabled", () => config.Enabled, v => config.Enabled = v);
            Toggle("startup", () => config.EnableStartup, v => config.EnableStartup = v);
            Toggle("bake", () => config.BakeImages, v => config.BakeImages = v);
            Toggle("rebuild", () => config.RebuildBakedImagesAtNextLaunch, v => config.RebuildBakedImagesAtNextLaunch = v);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Monitor.Log("Settings menu unavailable: " + ex.GetType().Name, LogLevel.Trace);
        }
    }

    private void OnRendered(object sender, RenderedEventArgs args)
    {
        try
        {
            if (PngReuse.Current?.Name == "startup" && (Game1.activeClickableMenu is not TitleMenu menu
                || TitleMenu.subMenu != null || !menu.HasActiveUser || !titleReady(menu)))
                return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Monitor.Log("Closing startup cache early: " + ex.GetType().Name, LogLevel.Warn);
        }
        PngReuse.TitleRendered();
        Helper.Events.Display.Rendered -= OnRendered;
    }

    [EventPriority(EventPriority.Low - 10000)]
    private void OnDayStarted(object sender, DayStartedEventArgs args) => PngReuse.Reset();
}
