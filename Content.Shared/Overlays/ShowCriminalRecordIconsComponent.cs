using Content.Shared.Inventory.Events;
using Robust.Shared.GameStates;

namespace Content.Shared.Overlays;

/// <summary>
///     This component allows you to see criminal record status of mobs.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ShowCriminalRecordIconsComponent : Component, IEquipmentHudComponent;
