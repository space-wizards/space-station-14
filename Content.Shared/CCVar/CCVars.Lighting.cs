using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    // SS13 uses #8589fa (blue)
    // The method of getting this value you can find in this PR https://github.com/space-wizards/space-station-14/pull/45208
    // TODO: Point the link to the doc site about making MapLights when it gets written
    public const string DefaultSpaceLightColor = "#223344";

    /// <summary>
    /// Default space light color, in sRGB hex.
    /// </summary>
    public static readonly CVarDef<string> SpaceLightColor =
        CVarDef.Create("light.space_light_color", DefaultSpaceLightColor, CVar.SERVERONLY);

    public static readonly CVarDef<bool> AmbientOcclusion =
        CVarDef.Create("light.ambient_occlusion", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly Color DefaultAmbientOcclusionColor = Color.FromHex("#04080FAA");

    /// <summary>
    /// Color of ambient occlusion.
    /// </summary>
    public static readonly CVarDef<string> AmbientOcclusionColor =
        CVarDef.Create("light.ambient_occlusion_color", DefaultAmbientOcclusionColor.ToHex(), CVar.CLIENTONLY);

    /// <summary>
    /// Render resolution scale for ambient occlusion.
    /// </summary>
    public static readonly CVarDef<float> AmbientOcclusionResolutionScale =
        CVarDef.Create("light.ambient_occlusion_resolution_scale", 0.5f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Distance in world-pixels of ambient occlusion.
    /// </summary>
    public static readonly CVarDef<float> AmbientOcclusionDistance =
        CVarDef.Create("light.ambient_occlusion_distance", 4f, CVar.CLIENTONLY);
}
