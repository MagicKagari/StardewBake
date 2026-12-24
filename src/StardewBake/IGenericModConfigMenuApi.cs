using StardewModdingAPI;

namespace StardewBake;

// The subset of Generic Mod Config Menu's public API used here. SMAPI maps it by name, so it must be public.
public interface IGenericModConfigMenuApi
{
    void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
    void AddParagraph(IManifest mod, Func<string> text);
    void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name,
        Func<string> tooltip = null, string fieldId = null);
}
