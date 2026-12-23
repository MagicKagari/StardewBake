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
    internal bool Valid => CacheSizeMiB is >= 1 and <= 256;
}

public sealed class ModEntry : Mod
{
    private Func<TitleMenu, bool> titleReady;

    public override void Entry(IModHelper helper)
    {
        Harmony harmony = null;
        try
        {
            // Don't rewrite existing configuration on every launch or overwrite invalid input.
            var config = helper.Data.ReadJsonFile<ModConfig>("config.json");
            if (config == null)
            {
                if (File.Exists(Path.Combine(helper.DirectoryPath, "config.json")))
                    throw new InvalidDataException("Invalid config.json");
                config = new ModConfig();
                helper.WriteConfig(config);
            }
            if (!config.Enabled)
            {
                Monitor.Log("Disabled by config. No patches installed.", LogLevel.Info);
                return;
            }
            if (!config.Valid || !PngReuse.Supported())
            {
                Monitor.Log("Skipped PNG reuse. Check the game build and CacheSizeMiB (1 to 256).", LogLevel.Warn);
                return;
            }

            // Use SMAPI's selected mod directory, including an alternate --mods-path.
            string mods = (string)AccessTools.Property(typeof(Constants), "ModsPath").GetValue(null);
            harmony = new Harmony(ModManifest.UniqueID);
            PngReuse.Install(harmony, mods, config,
                () => Context.IsSplitScreen || Game1.multiplayerMode != Game1.singlePlayer,
                (message, level) => Monitor.Log(message, level));

            if (config.EnableStartup)
            {
                titleReady = AccessTools.DeclaredMethod(typeof(TitleMenu), "ShouldAllowInteraction", Type.EmptyTypes)
                    .CreateDelegate<Func<TitleMenu, bool>>();
                helper.Events.Display.Rendered += OnRendered;
            }
            helper.Events.GameLoop.DayStarted += OnDayStarted;
            helper.Events.GameLoop.Saving += (_, _) => PngReuse.Reset();
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => PngReuse.Reset();
            helper.Events.GameLoop.OneSecondUpdateTicked += (_, _) => PngReuse.CheckTimeout();
            Monitor.Log($"PNG reuse active. CacheSizeMiB={config.CacheSizeMiB} EnableStartup={config.EnableStartup}", LogLevel.Info);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            PngReuse.Disable("Initialization failed.");
            try { harmony?.UnpatchAll(ModManifest.UniqueID); }
            catch (Exception cleanup) { Monitor.Log("Inactive hook cleanup failed: " + cleanup.GetType().Name, LogLevel.Warn); }
            Monitor.Log($"Skipped PNG reuse ({ex.GetType().Name}). Using SMAPI's decoder.", LogLevel.Warn);
            Monitor.Log(ex.ToString(), LogLevel.Trace);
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
