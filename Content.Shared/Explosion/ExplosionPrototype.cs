using Content.Shared.Audio;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Explosion;

/// <summary>
///     Explosion Prototype. Determines damage, tile break probabilities, and visuals.
/// </summary>
/// <remarks>
///     Does not currently support prototype hot-reloading. The explosion-intensity required to destroy airtight
///     entities is evaluated and stored by the explosion system. Adding or removing a prototype would require updating
///     that map of airtight entities. This could be done, but is just not yet implemented.
/// </remarks>
[Prototype]
public sealed partial class ExplosionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    ///     Damage to deal to entities. This is scaled by the explosion intensity.
    /// </summary>
    [DataField("damagePerIntensity", required: true)]
    public DamageSpecifier DamagePerIntensity = default!;

    /// <summary>
    ///     Amount of firestacks to apply in addition to igniting.
    /// </summary>
    [DataField]
    public float? FireStacks;

    /// <summary>
    ///     Temperature of the explosion
    /// </summary>
    [DataField]
    public float? Temperature;

    /// <summary>
    ///     This set of points, together with <see cref="_tileBreakIntensity"/> define a function that maps the
    ///     explosion intensity to a tile break chance via linear interpolation.
    /// </summary>
    [DataField("tileBreakChance")]
    public float[] _tileBreakChance = { 0f, 1f };

    /// <summary>
    ///     This set of points, together with <see cref="_tileBreakChance"/> define a function that maps the
    ///     explosion intensity to a tile break chance via linear interpolation.
    /// </summary>
    [DataField("tileBreakIntensity")]
    public float[] _tileBreakIntensity = { 0f, 15f };

    /// <summary>
    ///     When a tile is broken by an explosion, the intensity is reduced by this amount and is used to try and
    ///     break the tile a second time. This is repeated until a roll fails or the tile has become space.
    /// </summary>
    /// <remarks>
    ///     If this number is too small, even relatively weak explosions can have a non-zero
    ///     chance to create a space tile.
    /// </remarks>
    [DataField("tileBreakRerollReduction")]
    public float TileBreakRerollReduction = 10f;

    /// <summary>
    /// Whether this explosion type leaves burnt decals on grid tiles it affects.
    /// </summary>
    [DataField]
    public bool BurntDecals = false;

    /// <summary>
    /// Minimum explosion intensity at a tile required to place any burnt decals.
    /// </summary>
    [DataField]
    public float BurntDecalMinIntensity = 1f;

    /// <summary>
    /// Controls how intensity scales the number of burnt decals placed per tile.
    /// One additional decal placement is attempted for every multiple of this value in the tile's explosion intensity.
    /// </summary>
    [DataField]
    public float BurntDecalIntensityPerDecal = 5f;

    /// <summary>
    /// Maximum number of burnt decals this explosion can place on a single tile per pass.
    /// </summary>
    [DataField]
    public int BurntDecalMaxPerExplosion = 2;

    /// <summary>
    ///     Color emitted by a point light at the center of the explosion.
    /// </summary>
    [DataField("lightColor")]
    public Color LightColor = Color.Orange;

    /// <summary>
    ///     Color used to modulate the fire texture.
    /// </summary>
    [DataField("fireColor")]
    public Color? FireColor;

    /// <summary>
    ///     If an explosion finishes in less than this many iterations, play a small sound instead.
    /// </summary>
    /// <remarks>
    ///     This value is tuned such that a minibomb is considered small, but just about anything larger is normal
    /// </remarks>
    [DataField("smallSoundIterationThreshold")]
    public int SmallSoundIterationThreshold = 6;

    /// <summary>
    /// How far away another explosion in the same tick can be and be combined.
    /// Total intensity is added to the original queued explosion.
    /// </summary>
    [DataField]
    public float MaxCombineDistance = 1f;

    /// <summary>
    /// Normal sound of the explosion.
    /// </summary>
    [DataField("sound")]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("Explosion");

/// <summary>
/// Sound if the explosion is small.
/// <seealso cref="SmallSoundIterationThreshold"/>
/// </summary>
    [DataField("smallSound")]
    public SoundSpecifier SmallSound = new SoundCollectionSpecifier("ExplosionSmall");

/// <summary>
/// Secondary sound that will be projected farther than normal sound.
/// </summary>
    [DataField("soundFar"), AllowStereo]
    public SoundSpecifier SoundFar = new SoundCollectionSpecifier("ExplosionFar", AudioParams.Default.AddVolume(2f));

    /// <summary>
    /// Secondary sound that will be projected farther than normal sound for a small explosion.
    /// </summary>
    [DataField("smallSoundFar"), AllowStereo]
    public SoundSpecifier SmallSoundFar = new SoundCollectionSpecifier("ExplosionSmallFar", AudioParams.Default.AddVolume(2f));

    /// <summary>
    /// The texture of the explosion.
    /// </summary>
    [DataField("texturePath")]
    public ResPath TexturePath = new("/Textures/Effects/fire.rsi");

    /// <summary>
    ///     How intense does the explosion have to be at a tile to advance to the next fire texture state?
    /// </summary>
    [DataField("intensityPerState")]
    public float IntensityPerState = 12;

    /// <summary>
    /// Number of states in the rsi of ResPath. To quote the original author:
    ///  Theres probably a better way to do this. Currently Atmos just hard codes a constant int, so I have no one to
    /// steal code from.
    /// </summary>
    [DataField("fireStates")]
    public int FireStates = 3;

    /// <summary>
    ///     Basic function for linear interpolation of the _tileBreakChance and _tileBreakIntensity arrays
    /// </summary>
    public float TileBreakChance(float intensity)
    {
        if (intensity >= _tileBreakIntensity[^1] || _tileBreakIntensity.Length == 1)
            return _tileBreakChance[^1];

        if (intensity <= _tileBreakIntensity[0])
            return _tileBreakChance[0];

        var i = Array.FindIndex(_tileBreakIntensity, k => k >= intensity);

        var slope = (_tileBreakChance[i] - _tileBreakChance[i - 1]) / (_tileBreakIntensity[i] - _tileBreakIntensity[i - 1]);
        return _tileBreakChance[i - 1] + slope * (intensity - _tileBreakIntensity[i - 1]);
    }
}
