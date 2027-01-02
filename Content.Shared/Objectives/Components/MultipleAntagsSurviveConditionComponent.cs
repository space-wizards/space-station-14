using Content.Shared.Antag;
using Content.Shared.Objectives.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Objectives.Components;

/// <summary>
/// Requires that a group of antags survives.
/// Can define minimum, maximum and specify which antags.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MultipleAntagsSurviveConditionSystem))]
public sealed partial class MultipleAntagsSurviveConditionComponent : Component
{
    /// <summary>
    /// The specific antag groups we are checking against/counting.
    /// </summary>
    [DataField(required: true)]
    public HashSet<ProtoId<AntagSpecifierPrototype>> Antags = [];

    /// <summary>
    /// Whether the holder of this objective must be alive as well, regardless of their antag status.
    /// </summary>
    [DataField]
    public bool SelfSurvive = true;

    /// <summary>
    /// The minimum amount of entities that needs to survive for this objective to be met.
    /// Inclusive.
    /// </summary>
    [DataField]
    public int MinAmount = 1;

    /// <summary>
    /// The maximum amount of entities that needs to survive for this objective to be met.
    /// Inclusive.
    /// </summary>
    [DataField]
    public int MaxAmount = int.MaxValue;
}
