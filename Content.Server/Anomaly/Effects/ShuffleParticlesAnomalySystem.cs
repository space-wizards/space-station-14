using Content.Server.Anomaly.Components;
using Content.Shared.Anomaly.Components;
using Robust.Shared.Random;

namespace Content.Server.Anomaly.Effects;

/// <summary>
/// Shuffles anomaly particle types in reaction to some events.
/// </summary>
public sealed partial class ShuffleParticlesAnomalySystem : EntitySystem
{
    [Dependency] private ServerAnomalySystem _anomaly = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <summary> Shuffles particles if comp has <see cref="ShuffleParticlesAnomalyComponent.ShuffleOnAdd"/> flag. </summary>
    [SubscribeLocalEvent]
    private void OnInit(Entity<ShuffleParticlesAnomalyComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<AnomalyComponent>(ent, out var anomalyComp))
            return;

        if (ent.Comp.ShuffleOnAdd && _random.Prob(ent.Comp.Prob))
            _anomaly.ShuffleParticlesEffect((ent, anomalyComp));
    }

    /// <summary> Rolls to shuffle particles if comp has <see cref="ShuffleParticlesAnomalyComponent.ShuffleOnParticleHit"/> flag. </summary>
    [SubscribeLocalEvent]
    private void OnAffectedByParticle(Entity<ShuffleParticlesAnomalyComponent> ent, ref AnomalyAffectedByParticleEvent args)
    {
        if (!TryComp<AnomalyComponent>(ent, out var anomalyComp))
            return;

        if (ent.Comp.ShuffleOnParticleHit && _random.Prob(ent.Comp.Prob))
            _anomaly.ShuffleParticlesEffect((args.Anomaly, anomalyComp));
    }

    /// <summary> Rolls to shuffle particles if comp has <see cref="ShuffleParticlesAnomalyComponent.ShuffleOnPulse"/> flag. </summary>
    [SubscribeLocalEvent]
    private void OnPulse(Entity<ShuffleParticlesAnomalyComponent> ent, ref AnomalyPulseEvent args)
    {
        if (!TryComp<AnomalyComponent>(ent, out var anomaly))
            return;

        if (ent.Comp.ShuffleOnPulse && _random.Prob(ent.Comp.Prob))
        {
            _anomaly.ShuffleParticlesEffect((ent, anomaly));
        }
    }
}
