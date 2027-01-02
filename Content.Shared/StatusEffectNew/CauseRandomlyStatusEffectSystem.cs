using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.StatusEffectNew.Systems;

/// <summary>
/// Handler for <see cref="CauseRandomlyStatusEffectComponent"/>.
/// </summary>
public sealed partial class CauseRandomlyStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StatusEffectComponent, CauseRandomlyStatusEffectComponent>();

        // Uid to add effect, status effect id, effect duration
        var statusEffectsToAdd = new List<(EntityUid, EntProtoId, TimeSpan)>();

        while (query.MoveNext(out var uid, out var effect, out var randomEffects))
        {
            if (_timing.CurTime < randomEffects.NextUpdate || effect.AppliedTo is not { } target)
                continue;

            var seed = SharedRandomExtensions.HashCodeCombine((int)_timing.CurTick.Value, GetNetEntity(uid).Id);
            var rand = new System.Random(seed);

            var intervalJitter = rand.NextFloat(-randomEffects.IntervalJitter, randomEffects.IntervalJitter);
            randomEffects.NextUpdate = _timing.CurTime + randomEffects.UpdateInterval * (1f + intervalJitter);

            foreach (var entry in randomEffects.Effects)
            {
                if (rand.Prob(entry.Probability))
                    statusEffectsToAdd.Add((target, entry.Effect, entry.Duration));
            }

            Dirty(uid, randomEffects);
        }

        // work around a concurrent modification exception
        foreach (var (target, proto, duration) in statusEffectsToAdd)
        {
            _statusEffects.TryAddStatusEffectDuration(target, proto, out _, duration);
        }
    }
}
