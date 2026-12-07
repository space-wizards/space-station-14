using Content.Shared.Damage.Prototypes;
using Content.Shared.DisplacementMap;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Body;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
public sealed partial class OrganDamageVisualsComponent : Component
{
    public HashSet<EntityUid> LayersInitialized = new();

    [DataField(required: true), AutoNetworkedField]
    public ResPath MaskPath;

    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<DamageGroupPrototype>, VisualOrganGroup> DamageGroups = new();

    /// <summary>
    /// Optional displacement data for this organ to apply to markings.
    /// Only applies to markings which support displacement data.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ProtoId<DisplacementDataPrototype>? Displacement;

    [DataField]
    public bool RemoveOverlayOnDropped;
}


[RegisterComponent, NetworkedComponent]
public sealed partial class DamageVisualsOnOrgansComponent : Component { }


[DataDefinition, Serializable, NetSerializable]
public sealed partial class VisualOrganGroup
{
    [DataField(required: true)]
    public List<FixedPoint2> Thresholds = new();

    [DataField(required: true)]
    public ResPath OverlayPath;

    [DataField]
    public Color? Color;

    [DataField]
    public bool ColorFromBlood;
}
