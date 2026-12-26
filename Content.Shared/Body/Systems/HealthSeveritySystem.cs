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

/// <summary>
/// Converts health-related values into alert severities.
/// </summary>
public sealed partial class HealthSeveritySystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private MobThresholdSystem _mobThresholdSystem = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    /// <summary>
    /// Converts bleeding progress into an alert severity.
    /// </summary>
    /// <inheritdoc cref="PercentageToSeverity" path="/param[@name='maxSeverity']"/>
    /// <inheritdoc cref="PercentageToSeverity" path="/returns"/>
    [PublicAPI]
    public short GetBleedSeverity(Entity<BloodstreamComponent?> ent, int maxSeverity)
    {
        return PercentageToSeverity(GetBleedPercent(ent), maxSeverity);
    }

    /// <summary>
    /// Gets bleeding as a fraction of the maximum bleed amount.
    /// </summary>
    /// <returns>A value from 0 to 1, or 0 if required data is unavailable.</returns>
    [PublicAPI]
    public float GetBleedPercent(Entity<BloodstreamComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return 0;

        return ent.Comp.BleedAmount / ent.Comp.MaxBleedAmount;
    }

    /// <summary>
    /// Converts damage progress for <paramref name="targetMobState"/> into an alert severity.
    /// </summary>
    /// <inheritdoc cref="GetDamagePercent" path="/param[@name='targetMobState']"/>
    /// <inheritdoc cref="PercentageToSeverity" path="/param[@name='maxSeverity']"/>
    /// <inheritdoc cref="GetDamagePercent" path="/param[@name='failurePercent']"/>
    /// <inheritdoc cref="GetDamagePercent" path="/param[@name='severityWithinBand']"/>
    /// <inheritdoc cref="PercentageToSeverity" path="/returns"/>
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

    /// <summary>
    /// Gets normalized damage progress towards the next threshold for <paramref name="targetMobState"/>.
    /// </summary>
    /// <param name="ent">The entity to check.</param>
    /// <param name="targetMobState">The state whose threshold band is measured.</param>
    /// <param name="failurePercent">Returned if the state or required thresholds are unavailable.</param>
    /// <param name="severityWithinBand">Whether progress starts at the target state's threshold instead of zero.</param>
    /// <returns>Progress from 0 to 1, or <paramref name="failurePercent"/> if unavailable.</returns>
    [PublicAPI]
    public float GetDamagePercent(
        Entity<MobStateComponent?, MobThresholdsComponent?, DamageableComponent?> ent,
        MobState targetMobState,
        float failurePercent = 0f,
        bool severityWithinBand = true)
    {
        if (targetMobState == MobState.Invalid)
            return failurePercent;

        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, ref ent.Comp3, logMissing: false))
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

    /// <summary>
    /// Converts pain progress into an alert severity.
    /// </summary>
    /// <inheritdoc cref="PercentageToSeverity" path="/param[@name='maxSeverity']"/>
    /// <inheritdoc cref="PercentageToSeverity" path="/returns"/>
    [PublicAPI]
    public short GetPainSeverity(
        Entity<DamageOverlayComponent?, InjurableComponent?, MobThresholdsComponent?, DamageableComponent?> ent,
        int maxSeverity)
    {
        return PercentageToSeverity(GetPainPercent(ent), maxSeverity);
    }

    /// <summary>
    /// Gets pain as a fraction of the incapacitation threshold, based on configured pain damage groups.
    /// </summary>
    /// <returns>A value from 0 to 1, or 0 if required data is unavailable.</returns>
    [PublicAPI]
    public float GetPainPercent(Entity<DamageOverlayComponent?, InjurableComponent?, MobThresholdsComponent?, DamageableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, ref ent.Comp3, ref ent.Comp4, logMissing: false))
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

    /// <summary>
    /// Converts asphyxiation progress into an alert severity.
    /// </summary>
    /// <inheritdoc cref="PercentageToSeverity" path="/param[@name='maxSeverity']"/>
    /// <inheritdoc cref="PercentageToSeverity" path="/returns"/>
    [PublicAPI]
    public short GetAsphyxiationSeverity(Entity<MobThresholdsComponent?, DamageableComponent?> ent, int maxSeverity)
    {
        return PercentageToSeverity(GetAsphyxiationPercent(ent), maxSeverity);
    }

    /// <summary>
    /// Gets airloss damage as a fraction of the incapacitation threshold.
    /// </summary>
    /// <returns>A value from 0 to 1, or 0 if required data is unavailable.</returns>
    [PublicAPI]
    public float GetAsphyxiationPercent(Entity<MobThresholdsComponent?, DamageableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, logMissing: false))
            return 0;

        if (!_mobThresholdSystem.TryGetIncapThreshold(ent.Owner, out var critThreshold, ent.Comp1))
            return 0;

        var damagePerGroup = _damageable.GetDamagePerGroup((ent.Owner, ent.Comp2));
        var oxygenLevel = 0f;

        if (damagePerGroup.TryGetValue("Airloss", out var oxyDamage))
            oxygenLevel = FixedPoint2.Min(1f, oxyDamage / critThreshold.Value).Float();

        return oxygenLevel;
    }

    /// <summary>
    /// Converts normalized progress into a clamped alert severity.
    /// </summary>
    /// <returns>A value from 0 to <paramref name="maxSeverity"/>.</returns>
    [PublicAPI]
    public short PercentageToSeverity(float value, int maxSeverity)
    {
        return (short)Math.Clamp(Math.Round(value * maxSeverity, MidpointRounding.ToZero), 0, maxSeverity);
    }
}
