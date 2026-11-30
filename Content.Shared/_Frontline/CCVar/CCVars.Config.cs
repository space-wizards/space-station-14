using Robust.Shared.Configuration;

namespace Content.Shared._Frontline.CCVar;

[CVarDefs]
public sealed class ConfigCVars
{
    /// <summary>
    ///     Whether to load the preset release CVars.
    ///     Even when true, these are only loaded if the game is compiled with <c>RELEASE</c> set.
    /// </summary>
    public static readonly CVarDef<bool> ConfigPresetRelease =
        CVarDef.Create("config.preset_release", true, CVar.SERVERONLY);
}
