using Robust.Shared.GameStates;

namespace Content.Shared.Foldable;

/// <summary>
/// Component that modifies fixtures of the entity on folding/unfolding.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class DynamicFoldableComponent : Component
{
    /// <summary>
    ///     The fixture to change collision on.
    /// </summary>
    [DataField(required: true)]
    public string FixtureId = string.Empty;
}
