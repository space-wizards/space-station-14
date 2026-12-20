namespace Content.Shared.Rockhill;

public static class RockhillSneakTuning
{
    public const float OwnerMinOpacity = 0.28f;
    public const float FadeOutSeconds = 0.45f;

    // The live Dev shadow below Medical measured 0.273; nearby lit paths measure 0.387 and 0.449.
    // The server uses raw linear light, not the darkness of floor pixels displayed on a monitor.
    public static float LightThreshold(int skill, bool wasHidden) =>
        0.30f + 0.05f * Math.Clamp(skill, 0, 10) + (wasHidden ? 0.025f : 0f);

    // Redmoon fades over 5 seconds for a novice and gets 0.8 seconds quicker per skill level.
    public static float FadeInSeconds(int skill) => Math.Max(0.2f, 5f - 0.8f * Math.Clamp(skill, 0, 10));

    // Quantize to one percent so a slowly moving actor does not stream tiny light fluctuations.
    // A maximum-skilled actor reaches the silhouette floor; a novice retains a little more opacity.
    public static byte OwnerOpacityPercent(float illumination, int skill)
    {
        var darkness = 1f - Math.Clamp(illumination, 0f, 1f);
        var strength = 0.62f + 0.01f * Math.Clamp(skill, 0, 10);
        var transparency = (int) MathF.Ceiling(100f * strength * MathF.Pow(darkness, 1.3f));
        return (byte) (100 - Math.Clamp(transparency, 0, 72));
    }

    // Keep a barely visible outline even for a master; only the observer uses this range.
    public static float ObserverConcealedOpacity(int skill) =>
        0.22f - 0.017f * Math.Clamp(skill, 0, 10);

    public static float ObserverHideSeconds(int skill) =>
        0.90f - 0.045f * Math.Clamp(skill, 0, 10);

    public static float InterpolateOpacity(float from, float to, float elapsed, float duration)
    {
        var t = Math.Clamp(elapsed / duration, 0f, 1f);
        // Linear interpolation keeps advancing at each retarget while crossing successive tiles.
        return from + (to - from) * t;
    }
}
