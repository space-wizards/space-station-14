using Robust.Shared.GameStates;

namespace Content.Shared.Interaction.Components;

/// <summary>
/// Status effect version of <see cref="UnremoveableComponent"/>.
/// </summary>
/// <remarks>Does NOT make the status effect unremovable, instead makes the afflicted entity unremovable.</remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UnremoveableStatusEffectComponent : Component
{
    /// <summary>
    /// If true, this status effect is removed when the parent entity is dropped.
    /// If false, only this component is removed (and might get reapplied by the remaining status effect).
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool DeleteOnDrop = true;
}
