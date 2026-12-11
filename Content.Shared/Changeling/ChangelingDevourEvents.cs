using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared.Changeling;

/// <summary>
/// Action event for Devour, someone has initiated a devour on someone, begin to windup.
/// </summary>
public sealed partial class ChangelingDevourActionEvent : EntityTargetActionEvent;

/// <summary>
/// A windup has either successfully been completed or has been canceled. If successful start the devouring DoAfter.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ChangelingDevourWindupDoAfterEvent : SimpleDoAfterEvent
{
    /// <summary>
    /// Multiplies the devour doafter duration. If 0, that doafter is skipped and the devour is instantaneous.
    /// </summary>
    public float DevourMultiplier = 1f;

    /// <summary>
    /// Whether the devour will break on damage.
    /// </summary>
    public bool BreakOnDamage = true;

    /// <summary>
    /// Override for the devour sound.
    /// If null, will use default.
    /// </summary>
    public SoundSpecifier? DevourSound;
}

/// <summary>
/// The Consumption DoAfter has either successfully been completed or was canceled.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ChangelingDevourConsumeDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a changeling when it is trying to devour another entity.
/// </summary>
[ByRefEvent]
public sealed partial class ChangelingDevourAttemptEvent : CancellableEntityEventArgs
{
    /// <summary>
    /// Multiplies the devour doafter duration. If 0, that doafter is skipped and the devour is instantaneous.
    /// </summary>
    public float DevourMultiplier = 1f;

    /// <summary>
    /// Multiplies the devour windup duration. If 0, that doafter is skipped and the devour goes straight to the consume. The windup is the part where the changeling reveals its uncanny mouth.
    /// </summary>
    public float WindupMultiplier = 1f;

    /// <summary>
    /// The entity getting devoured.
    /// </summary>
    public EntityUid Target;

    /// <summary>
    /// Whether the devour will break on damage.
    /// </summary>
    public bool BreakOnDamage = true;

    /// <summary>
    /// Sound to override the devour sound with.
    /// If null, will stay default.
    /// </summary>
    public SoundSpecifier? DevourSound;
}
