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
        return PercentageToSeverity(GetBleedPercent(ent), maxSeverity);
    }

    [PublicAPI]
    public float GetBleedPercent(Entity<BloodstreamComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return 0;

        return ent.Comp.BleedAmount / ent.Comp.MaxBleedAmount;
    }

    [PublicAPI]
    public short GetDamageSeverity(
        Entity<MobStateComponent?, MobThresholdsComponent?, DamageableComponent?> ent,
        MobState targetMobState,
        int maxSeverity,
        float failurePercent = 0f,
        bool severityWithinBand = true)
    {
        return PercentageToSeverity(
            GetDamagePercent(ent,
                targetMobState,
                failurePercent: failurePercent,
                severityWithinBand: severityWithinBand),
            maxSeverity);
    }

    [PublicAPI]
    public float GetDamagePercent(
        Entity<MobStateComponent?, MobThresholdsComponent?, DamageableComponent?> ent,
        MobState targetMobState,
        float failurePercent = 0f,
        bool severityWithinBand = true)
    {
        if (targetMobState == MobState.Invalid)
            return failurePercent;

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, ref ent.Comp3))
            return failurePercent;

        if (!_mobStateSystem.HasState(ent, targetMobState))
            return failurePercent;

        if (ent.Comp1.CurrentState != targetMobState)
            return ent.Comp1.CurrentState < targetMobState ? 0f : 1f;

        if (!_mobThresholdSystem.TryGetNextState(ent, targetMobState, out var nextState, ent.Comp2))
            return failurePercent;

        var totalDamage = _damageable.GetTotalDamage((ent.Owner, ent.Comp3));

        if (!_mobThresholdSystem.TryGetThresholdForState(ent, nextState.Value, out var threshold, ent.Comp2))
            return failurePercent;

        FixedPoint2? targetThreshold = null;
        if (severityWithinBand)
            _mobThresholdSystem.TryGetThresholdForState(ent, targetMobState, out targetThreshold, ent.Comp2);

        var ratio = ((totalDamage - (targetThreshold ?? 0f)) / (threshold - (targetThreshold ?? 0f))).Value.Float();
        return Math.Clamp(ratio, 0f, 1f);
    }

    [PublicAPI]
    public short GetPainSeverity(
        Entity<DamageOverlayComponent?, InjurableComponent?, MobThresholdsComponent?, DamageableComponent?> ent,
        int maxSeverity)
    {
        return PercentageToSeverity(GetPainPercent(ent), maxSeverity);
    }

    [PublicAPI]
    public float GetPainPercent(
        Entity<DamageOverlayComponent?, InjurableComponent?, MobThresholdsComponent?, DamageableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, ref ent.Comp3, ref ent.Comp4))
            return 0;

        if (!_mobThresholdSystem.TryGetIncapThreshold(ent.Owner, out var critThreshold, ent.Comp3))
            return 0;

        var damagePerGroup = _damageable.GetDamagePerGroup((ent.Owner, ent.Comp4));

        FixedPoint2 painLevelAccumulator = 0;
        var painLevel = 0f;

        if (_statusEffects.TryEffectsWithComp<PainNumbnessStatusEffectComponent>(ent, out _))
            return painLevel;

        foreach (var painDamageType in ent.Comp2.PainDamageGroups)
        {
            damagePerGroup.TryGetValue(painDamageType, out var painDamage);
            painLevelAccumulator += painDamage;
        }

        painLevel = FixedPoint2.Min(1f, painLevelAccumulator / critThreshold.Value).Float();

        if (painLevel < 0.05f) // Don't show damage overlay if they're near enough to max.
            painLevel = 0;

        return painLevel;
    }

    [PublicAPI]
    public short GetAsphyxiationSeverity(Entity<MobThresholdsComponent?, DamageableComponent?> ent, int maxSeverity)
    {
        return PercentageToSeverity(GetAsphyxiationPercent(ent), maxSeverity);
    }

    [PublicAPI]
    public float GetAsphyxiationPercent(Entity<MobThresholdsComponent?, DamageableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2))
            return 0;

        if (!_mobThresholdSystem.TryGetIncapThreshold(ent.Owner, out var critThreshold, ent.Comp1))
            return 0;

        var damagePerGroup = _damageable.GetDamagePerGroup((ent.Owner, ent.Comp2));
        var oxygenLevel = 0f;

        if (damagePerGroup.TryGetValue("Airloss", out var oxyDamage))
            oxygenLevel = FixedPoint2.Min(1f, oxyDamage / critThreshold.Value).Float();

        return oxygenLevel;
    }

    [PublicAPI]
    public short PercentageToSeverity(float value, int maxSeverity)
    {
        return (short)Math.Clamp(Math.Round(value * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
    }
}
