using Content.Shared.Botany.Systems;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Botany.Components;

/// <summary>
/// Component for plant harvesting process.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(PlantHarvestSystem))]
public sealed partial class PlantHarvestComponent : Component
{
    /// <summary>
    /// Harvest repeat type.
    /// </summary>
    [DataField, AutoNetworkedField]
    public HarvestType HarvestRepeat = HarvestType.NoRepeat;

    /// <summary>
    /// Tool quality that allows harvesting the plant instead of using bare hands.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> HarvestToolQuality = "Slicing";
}

/// <summary>
/// Harvest options for plants.
/// </summary>
[Serializable, NetSerializable]
public enum HarvestType
{
    /// <summary>
    /// Plant is removed on harvest.
    /// </summary>
    NoRepeat,

    /// <summary>
    /// Plant makes produce every Production ticks.
    /// </summary>
    Repeat,

    /// <summary>
    /// Repeat, plus produce is dropped on the ground near the plant automatically.
    /// </summary>
    SelfHarvest
}
