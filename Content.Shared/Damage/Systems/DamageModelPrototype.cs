using Robust.Shared.Prototypes;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Marker to specify, which damage model an entity can be using.
/// </summary>
[Prototype]
public sealed partial class DamageModelPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField] public string ID { get; private set; } = default!;
}
