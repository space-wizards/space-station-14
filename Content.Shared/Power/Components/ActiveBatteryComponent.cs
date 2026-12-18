using Content.Shared.Power.EntitySystems;

namespace Content.Shared.Power.Components;

[RegisterComponent, UnsavedComponent]
[Access(typeof(SharedBatterySystem))]
public sealed partial class ActiveBatteryComponent : Component
{
    // Shifted in SharedBatterySystem.OnActiveBatteryUnpaused.
    [ViewVariables]
    public TimeSpan NextStateChange;
}

[RegisterComponent, UnsavedComponent]
[Access(typeof(SharedBatterySystem))]
public sealed partial class ActiveBatteryRechargerComponent : Component;
