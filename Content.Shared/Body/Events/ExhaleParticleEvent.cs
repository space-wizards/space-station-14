using Robust.Shared.Serialization;

namespace Content.Shared.Body.Events;

[Serializable, NetSerializable]
public sealed class ExhaleParticleEvent(NetEntity target) : EntityEventArgs
{
    public NetEntity Target = target;
}
