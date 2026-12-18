using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Body;

/// <summary>
/// Defines an organ that applies markings on top of the layer specified in <see cref="VisualOrganComponent" />
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
[Access(typeof(SharedVisualBodySystem))]
public sealed partial class VisualOrganMarkingsComponent : Component
{
    /// <summary>
    /// Defines the type of markings this organ can take
    /// </summary>
    [DataField(required: true), AlwaysPushInheritance]
    public OrganMarkingData MarkingData = default!;

    /// <summary>
    /// The list of markings this organ is currently providing to the entity
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<HumanoidVisualLayers, List<Marking>> Markings = new();

    /// <summary>
    /// Layers that are eligible for hiding based on e.g. clothing
    /// </summary>
    [DataField, AutoNetworkedField, AlwaysPushInheritance]
    public HashSet<HumanoidVisualLayers> HideableLayers = new();

    /// <summary>
    /// Hidden Layers
    /// </summary>
    [DataField, AutoNetworkedField, AlwaysPushInheritance]
    public HashSet<HumanoidVisualLayers> HiddenLayers = new();

    /// <summary>
    /// Optional displacement data for this organ to apply to markings.
    /// Only applies to markings which support displacement data.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>> MarkingsDisplacement = new();
}

/// <summary>
/// Defines the layers and group an organ takes markings for
/// </summary>
[DataDefinition]
[Serializable, NetSerializable]
public partial record struct OrganMarkingData
{
    [DataField(required: true), AlwaysPushInheritance]
    public HashSet<HumanoidVisualLayers> Layers = default!;

    /// <summary>
    /// The type of organ this is for markings
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MarkingsGroupPrototype> Group = default!;
}
