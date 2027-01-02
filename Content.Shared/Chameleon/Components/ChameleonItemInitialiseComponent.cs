using Content.Shared.Chameleon.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// On spawn sets the Chameleon Item to mimic a random entity in the initialise list
/// Requires <see cref="ChameleonItemComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemInitialiseComponent : Component
{
    /// <summary>
    /// A list of protoID's chosen from randomly to assign what this entity will initially start off looking like.
    /// </summary>
    /// <remarks>
    /// This method is chosen over just randomly choosing from *any* valid entity to allow for a more fine-tuned list of nonsuspicious entities.
    /// </remarks>
    [DataField(required: true)]
    public List<EntProtoId> InitialiseList;
}
