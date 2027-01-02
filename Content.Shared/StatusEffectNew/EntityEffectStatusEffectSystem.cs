using Content.Shared.EntityEffects;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// This handles entity effects caused by status effects.
/// </summary>
public sealed partial class EntityEffectStatusEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedEntityEffectsSystem _entityEffects = default!;

    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<PeriodicEntityEffectStatusEffectComponent> effect, ref StatusEffectAppliedEvent args)
    {
        effect.Comp.NextEffect = _timing.CurTime + MathHelper.Max(effect.Comp.Interval, effect.Comp.InitialDelay);
        Dirty(effect);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;

        var query = EntityQueryEnumerator<PeriodicEntityEffectStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out var uid, out var periodicEffect, out var statusEffect))
        {
            if (!statusEffect.Applied || periodicEffect.NextEffect > curTime)
                continue;

            periodicEffect.NextEffect = curTime + periodicEffect.Interval;
            Dirty(uid, periodicEffect);

            if (statusEffect.AppliedTo is not { } affected
                || periodicEffect.Effects is not { } effects
                || !_random.Prob(periodicEffect.Chance))
                continue;

            _entityEffects.ApplyEffects(affected, effects);
        }
    }
}
