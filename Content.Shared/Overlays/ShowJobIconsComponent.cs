using Content.Shared.Inventory.Events;
using Robust.Shared.GameStates;

namespace Content.Shared.Overlays;

/// <summary>
///     This component allows you to see job icons above mobs.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ShowJobIconsComponent : Component, IEquipmentHudComponent;
