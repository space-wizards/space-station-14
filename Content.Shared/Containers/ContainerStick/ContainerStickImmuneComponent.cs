using Robust.Shared.GameStates;

namespace Content.Shared.Containers.ContainerStick;

/// <summary>
/// This component indicates the entity ignores <see cref="ContainerStickStatusEffectComponent"/>.
/// </summary>
/// <remarks>Careful adding this to player content! It has strong design implications!</remarks>
[RegisterComponent, NetworkedComponent]
[Access(typeof(ContainerStickStatusEffectSystem))]
public sealed partial class ContainerStickImmuneComponent : Component;
