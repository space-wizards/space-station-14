using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DamageOverlay;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Traits.Assorted;
using JetBrains.Annotations;

namespace Content.Shared.Body.Systems;

public sealed partial class HealthSeveritySystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private MobThresholdSystem _mobThresholdSystem = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    [PublicAPI]
    public short GetBleedSeverity(Entity<BloodstreamComponent?> ent, int maxSeverity)
    {
        if (!Resolve(ent, ref ent.Comp))
            return 0;

        var severity = (short)Math.Clamp(Math.Round(ent.Comp.BleedAmount / ent.Comp.MaxBleedAmount * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
        return severity;
    }

    [PublicAPI]
    public short GetDamageSeverity(Entity<MobStateComponent?, MobThresholdsComponent?, DamageableComponent?> ent, int maxSeverity, MobState targetMobState, short failureState = 0, bool severityWithinBand = true)
    {
        if (targetMobState == MobState.Invalid)
            return failureState;

        if (!Resolve(ent, ref ent.Comp1) || !Resolve(ent, ref ent.Comp2) || !Resolve(ent, ref ent.Comp3))
            return failureState;

        if (!_mobStateSystem.HasState(ent, targetMobState))
            return failureState;

        if (ent.Comp1.CurrentState != targetMobState)
            return (short)(ent.Comp1.CurrentState < targetMobState ? 0 : maxSeverity);

        if (!_mobThresholdSystem.TryGetNextState(ent, targetMobState, out var nextState, ent.Comp2))
            return failureState;

        var totalDamage = _damageable.GetTotalDamage((ent.Owner, ent.Comp3));

        if (!_mobThresholdSystem.TryGetThresholdForState(ent, nextState.Value, out var threshold, ent.Comp2))
            return failureState;

        FixedPoint2? targetThreshold = null;
        if (severityWithinBand)
            _mobThresholdSystem.TryGetThresholdForState(ent, targetMobState, out targetThreshold, ent.Comp2);

        var ratio = ((totalDamage - (targetThreshold ?? 0f)) / (threshold - (targetThreshold ?? 0f))).Value.Float();
        var severity = (short)Math.Clamp(Math.Round(ratio * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
        return severity;
    }

    [PublicAPI]
    public short GetPainSeverity(Entity<DamageOverlayComponent?, InjurableComponent?, MobThresholdsComponent?, DamageableComponent?> ent, int maxSeverity)
    {
        if (!Resolve(ent, ref ent.Comp1) || !Resolve(ent, ref ent.Comp2) || !Resolve(ent, ref ent.Comp3) || !Resolve(ent, ref ent.Comp4))
            return 0;

        if (!_mobThresholdSystem.TryGetIncapThreshold(ent.Owner, out var critThreshold, ent.Comp3))
            return 0;

        var damagePerGroup = _damageable.GetDamagePerGroup((ent.Owner, ent.Comp4));

        FixedPoint2 painLevelAccumulator = 0;
        float painLevel = 0;

        if (!_statusEffects.TryEffectsWithComp<PainNumbnessStatusEffectComponent>(ent, out _))
        {
            foreach (var painDamageType in ent.Comp2.PainDamageGroups)
            {
                damagePerGroup.TryGetValue(painDamageType, out var painDamage);
                painLevelAccumulator += painDamage;
            }

            painLevel = FixedPoint2.Min(1f, painLevelAccumulator / critThreshold.Value).Float();

            if (painLevel < 0.05f) // Don't show damage overlay if they're near enough to max.
            {
                painLevel = 0;
            }
        }

        return (short)Math.Clamp(Math.Round(painLevel * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
    }

    [PublicAPI]
    public short GetAsphyxiationSeverity(Entity<MobThresholdsComponent?, DamageableComponent?> ent, int maxSeverity)
    {
        if (!Resolve(ent, ref ent.Comp1) || !Resolve(ent, ref ent.Comp2))
            return 0;

        if (!_mobThresholdSystem.TryGetIncapThreshold(ent.Owner, out var critThreshold, ent.Comp1))
            return 0;

        var damagePerGroup = _damageable.GetDamagePerGroup((ent.Owner, ent.Comp2));

        float oxygenLevel = 0f;

        if (damagePerGroup.TryGetValue("Airloss", out var oxyDamage))
        {
            oxygenLevel = FixedPoint2.Min(1f, oxyDamage / critThreshold.Value).Float();
        }

        return (short)Math.Clamp(Math.Round(oxygenLevel * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
    }
}
