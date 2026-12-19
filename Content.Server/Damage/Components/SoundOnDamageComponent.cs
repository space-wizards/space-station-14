using Content.Server.Damage.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.Damage.Components;

/// <summary>
/// Plays a sound when this entity takes damage.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(SoundOnDamageSystem))]
public sealed partial class SoundOnDamageComponent : Component
{
    /// <summary>
    /// The sound to play when taking damage.
    /// </summary>
    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    /// <summary>
    /// Minimum time between sounds.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The earliest time at which the sound may play again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextSoundTime;
}
