using Robust.Shared.Prototypes;

namespace Content.Shared.Containers;

/// <summary>
///     Component for spawning entity prototypes into containers on map init.
/// </summary>
/// <remarks>
///     Simpler and slightly faster with selection than <see cref="EntityTableContainerFillComponent"/>, though lacks the versatility.
///     Should only be used for containers that both expect no duplicates and don't gain a benefit from randomised selection.
/// </remarks>
[RegisterComponent]
public sealed partial class ContainerFillComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, List<EntProtoId>> Containers = new();

    /// <summary>
    ///     If true, entities spawned via the construction system will not have entities spawned into containers managed
    ///     by the construction system.
    /// </summary>
    [DataField]
    public bool IgnoreConstructionSpawn = true;
}
