using Robust.Shared.Prototypes;

namespace Content.Shared.Zombies.Components;

/// <summary>
/// This is used for a zombie that cannot be cured by any methods. Gives a succumb to zombie infection action.
/// </summary>
/// <remarks> We don't network this component for anti-cheat purposes.</remarks>
[RegisterComponent]
public sealed partial class IncurableZombieComponent : Component
{
    /// <summary>
    /// The Prototype ID of the action entity.
    /// </summary>
    [DataField]
    public EntProtoId ZombifySelfActionPrototype = "ActionTurnUndead";

    /// <summary>
    /// The entity UID of the action.
    /// </summary>
    [DataField]
    public EntityUid? Action;
}
