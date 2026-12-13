using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Changeling.Components;

/// <summary>
/// Forcefully transforms changelings and non changelings. Use only in conjunction with <see cref="StatusEffectComponent"/>, on the status effect entity.
/// </summary>
[NetworkedComponent, RegisterComponent]
public sealed partial class ChangelingTransformedStatusEffectComponent : Component
{
    /// <summary>
    /// Transformation key that should be unique per transformation source.
    /// </summary>
    [DataField]
    public string Key = "";

    /// <summary>
    /// Priority of the transformation versus other effects (higher is stronger)
    /// </summary>
    [DataField]
    public int Priority;

    /// <summary>
    /// Ift his isn't null, the affected entity will be transformed into a copy of this one.
    /// </summary>
    [DataField]
    public EntityUid? Entity;

    /// <summary>
    /// If this isn't null (it has higher priority than the <see cref="Entity"/> field), the affected entity will be transformed into an instantiated form of this prototype.
    /// </summary>
    [DataField]
    public EntProtoId? EntityPrototype;
}
