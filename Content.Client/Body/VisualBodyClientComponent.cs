using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.Prototypes;

namespace Content.Client.Body;

/// <summary>
/// This is a client only data tracker.
/// It should never be saved or added via YAML.
/// </summary>
[RegisterComponent]
public sealed partial class VisualBodyClientComponent : Component
{
    /// <summary>
    /// This is used to track which entity markings are applied to and to track which markings have layers.
    /// This is needed for layer cleanup after organs are removed.
    /// </summary>
    public Dictionary<EntityUid, List<Marking>> AppliedMarkingsByTarget = new();
}
