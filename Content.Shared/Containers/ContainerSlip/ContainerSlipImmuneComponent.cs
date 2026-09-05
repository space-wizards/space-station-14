using Robust.Shared.GameStates;

namespace Content.Shared.Containers.ContainerSlip;

/// <summary>
/// This component indicates that an entity ignores the <see cref="ContainerSlipStatusEffectComponent"/>.
/// </summary>
/// <remarks>Careful adding this to player content! It has strong design implications!</remarks>
[RegisterComponent, NetworkedComponent]
[Access(typeof(ContainerSlipStatusEffectSystem))]
public sealed partial class ContainerSlipImmuneComponent : Component;
