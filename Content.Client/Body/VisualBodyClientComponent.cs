using Content.Shared.Humanoid.Markings;

namespace Content.Client.Body;

/// <summary>
/// This is a client only data tracker, related to visuals of humanoid body,
/// including body markings.
/// </summary>
/// <remarks>
/// WARNING!!!
/// It should never be saved or added via YAML.
/// </remarks>
[RegisterComponent]
public sealed partial class VisualBodyClientComponent : Component
{
    /// <summary>
    /// This is used to track which entity markings are applied to what and to track which markings have layers.
    /// This is needed for layer cleanup after organs are removed.
    /// </summary>
    [DataField]
    public Dictionary<EntityUid, List<Marking>> AppliedMarkingsByTarget = new();
}
