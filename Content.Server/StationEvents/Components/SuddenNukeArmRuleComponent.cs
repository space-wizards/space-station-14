namespace Content.Server.StationEvents.Components;

[RegisterComponent]
public sealed partial class SuddenNukeArmRuleComponent : Component
{
    /// <summary>
    /// The nuke picked for arming.
    /// </summary>
    [DataField]
    public EntityUid? PickedNuke;

    /// <summary>
    /// Whether the picked nuke detonated.
    /// </summary>
    [DataField]
    public bool Detonated;
}
