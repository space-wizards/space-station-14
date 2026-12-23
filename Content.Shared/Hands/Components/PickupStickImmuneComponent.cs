using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared.Hands.Components;

/// <summary>
/// This component indicates the entity ignores <see cref="PickupStickStatusEffectComponent"/>.
/// </summary>
/// <remarks>Careful adding this to player content! It has strong design implications!</remarks>
[RegisterComponent, NetworkedComponent]
[Access(typeof(PickupStatusEffectSystem))]
public sealed partial class PickupStickImmuneComponent : Component;
