using Robust.Shared.Serialization;

namespace Content.Shared.Body.Events;

/// <summary>
/// Networked event that is raised on every client in PVS range when entity with <see cref="ExhaleVisualsComponent"/> should create exhale particle.
/// </summary>
/// <param name="target">Target entity that creates breath particle</param>
[Serializable, NetSerializable]
public sealed class ExhaleParticleEvent(NetEntity target) : EntityEventArgs
{
    public NetEntity Target = target;
}
