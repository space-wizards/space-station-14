using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Body.Components;

/// <summary>
/// This is used for...
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BreathParticleComponent : Component
{
    [ViewVariables]
    [AutoNetworkedField]
    public Vector2 Offset;

    [ViewVariables]
    [AutoNetworkedField]
    public int DrawDepth;
}

[Serializable, NetSerializable]
public sealed class SendEv : EntityEventArgs;
