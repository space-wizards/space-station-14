using Robust.Shared.GameStates;

namespace Content.Shared.Actions.Components;

/// <summary>
/// Marker component for when <see cref="ActionDrainsSatiationComponent"/> is currently active.
/// Used to optimize queries.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(ActionDrainsSatiationSystem))]
public sealed partial class ActiveActionDrainsSatiationComponent : Component;
