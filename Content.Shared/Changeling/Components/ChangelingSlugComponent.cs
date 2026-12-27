using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// Allows a changeling slug to take over a corpse and become a full changeling again.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingSlugComponent : Component
{
    /// <summary>
    /// The action granted for taking over a corpse.
    /// </summary>
    [DataField]
    public EntProtoId? Action = "ActionChangelingTakeOverCorpse";

    /// <summary>
    /// The action entity associated with taking over a corpse.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// How long it takes to take over a corpse.
    /// </summary>
    [DataField]
    public TimeSpan TakeOverDuration = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Whether the body should automatically enter regen stasis after being taken over.
    /// </summary>
    [DataField]
    public bool AutoStasis = true;

    /// <summary>
    /// The multiplier for the duration of the automatic stasis.
    /// </summary>
    [DataField]
    public float AutoStasisDurationMultiplier = 1f;

    /// <summary>
    /// The sound to play when starting the takeover.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Effects/Changeling/headslug_infest.ogg");
}

/// <summary>
/// Action event for taking over a corpse.
/// </summary>
[ByRefEvent]
public sealed partial class ChangelingTakeOverCorpseActionEvent : EntityTargetActionEvent;

/// <summary>
/// DoAfter event for the takeover process.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ChangelingTakeOverCorpseDoAfterEvent : SimpleDoAfterEvent;
