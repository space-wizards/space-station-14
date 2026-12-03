namespace Content.Shared.Foldable;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent]
public sealed partial class DynamicFoldableComponent : Component
{
    /// <summary>
    ///     The fixture to change collision on.
    /// </summary>
    [DataField(required: true)]
    public string FixtureId = string.Empty;
}
