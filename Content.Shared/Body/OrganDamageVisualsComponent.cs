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
/// <summary>
/// Applied to organs, gives data for displaying damage overlay.
/// </summary>
public sealed partial class OrganDamageVisualsComponent : Component
{
    /// <summary>
    /// Tracks the layers added by the damage overlay system
    /// </summary>
    public HashSet<EntityUid> LayersInitialized = new();

    /// <summary>
    /// Path to the rsi which contains the mask for this organ.
    /// The rsi file must have a mask with the name of <see cref="VisualOrganComponent.Layer">
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ResPath MaskPath;

    /// <summary>
    /// The damage groups which will cause a damage overlay with the data for their overlay.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<DamageGroupPrototype>, VisualOrganGroup> DamageGroups = new();

    /// <summary>
    /// Optional displacement data for this organ to apply to markings.
    /// Only applies to markings which support displacement data.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ProtoId<DisplacementDataPrototype>? Displacement;

    /// <summary>
    /// If the overlay will be removed when the organ is removed from the body.
    /// </summary>
    [DataField]
    public bool RemoveOverlayOnDropped;
}


[RegisterComponent, NetworkedComponent]
/// <summary>
/// Marks a body for being able to use the damage overlay per organ.
/// Mutually exclusive with DamageVisualsComponent.
/// </summary>
public sealed partial class DamageVisualsOnOrgansComponent : Component { }

[DataDefinition, Serializable, NetSerializable]
/// <summary>
/// Data for damage group.
/// </summary>
public sealed partial class VisualOrganGroup
{
    /// <summary>
    /// Thresholds of damage within that group for the organ to display each overlay.
    /// Depending on the damage model used on the body this may either be the total bodies damage
    /// or the damage on the specific organ.
    /// The first item in this will show the threshold when above it.
    /// </summary>
    [DataField(required: true)]
    public List<FixedPoint2> Thresholds = new();

    /// <summary>
    /// RSI path to the damage overlays.
    /// The overlays should be named "{damageType}{ThresholdIndex}"
    /// Starting at index one for the first threshold.
    /// </summary>
    [DataField(required: true)]
    public ResPath OverlayPath;

    /// <summary>
    /// Color to apply to the damage overly.
    /// </summary>
    [DataField]
    public Color? Color;

    /// <summary>
    /// If the color of the overlay should come from the blood.
    /// Will be overridden by <see cref="Color">
    /// </summary>
    [DataField]
    public bool ColorFromBlood;
}
