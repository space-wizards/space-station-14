using Robust.Shared.Prototypes;

namespace Content.Server.StationEvents.Components;

[RegisterComponent]
public sealed partial class FalseAlarmRuleComponent : Component
{
    /// <summary>
    /// Restricts which station events can be mimicked. Only events in this list that also have a
    /// start announcement are valid targets. When empty, any station event with a start announcement
    /// can be mimicked.
    /// </summary>
    [DataField]
    public List<EntProtoId> Whitelist = [];
}
