using Robust.Shared.Prototypes;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Marker which represents which damage model an entity is using.
/// </summary>
[Prototype]
public sealed partial class DamageModelPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField] public string ID { get; private set; } = default!;
}
