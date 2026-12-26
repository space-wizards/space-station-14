using Content.Shared.Damage.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Timing;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// This handles passive damage being dealt/healed on entities with either the component or statuseffect.
/// </summary>
public sealed partial class PassiveDamageSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    [Dependency] private EntityQuery<MobStateComponent> _mobStateQuery;
    [Dependency] private EntityQuery<DamageableComponent> _damageableQuery;

    #region Subscriptions

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<PassiveDamageComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextDamage = _timing.CurTime + MathHelper.Max(ent.Comp.Interval, ent.Comp.InitialDelay);
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnDamageTaken(Entity<PassiveDamageComponent> ent, ref DamageDealtEvent args)
    {
        if (ent.Comp.IntervalHaltOnDamageTaken == TimeSpan.Zero || !args.AnyPositive)
            return;

        var proposedUpdateTime = _timing.CurTime + ent.Comp.IntervalHaltOnDamageTaken;
        if (proposedUpdateTime <= ent.Comp.NextDamage)
            return;

        ent.Comp.NextDamage = proposedUpdateTime;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void BeforeStatusEffectAdded(Entity<PassiveDamageComponent> mob, ref BeforeStatusEffectAddedEvent args)
    {
        if (!_damageableQuery.HasComp(mob) || !_mobStateQuery.HasComp(mob))
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<PassiveDamageComponent> effect, ref StatusEffectAppliedEvent args)
    {
        effect.Comp.NextDamage = _timing.CurTime + MathHelper.Max(effect.Comp.Interval, effect.Comp.InitialDelay);
        Dirty(effect);
    }

    [SubscribeLocalEvent]
    private void OnStatusEffectDamageTaken(Entity<PassiveDamageComponent> effect, ref StatusEffectRelayedEvent<DamageDealtEvent> args)
    {
        if (effect.Comp.IntervalHaltOnDamageTaken == TimeSpan.Zero || !args.Args.AnyPositive)
            return;

        var proposedUpdateTime = _timing.CurTime + effect.Comp.IntervalHaltOnDamageTaken;
        if (proposedUpdateTime <= effect.Comp.NextDamage)
            return;

        effect.Comp.NextDamage = proposedUpdateTime;
        Dirty(effect);
    }

    #endregion

    // Every tick, attempt to damage entities
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var curTime = _timing.CurTime;

        // Go through every entity with the component
        var query = EntityQueryEnumerator<PassiveDamageComponent, DamageableComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var passiveDamage, out var damageable, out var mobState))
        {
            TryProcessPassiveDamage(passiveDamage, curTime, uid, uid, mobState, damageable);
        }

        // This goes through every status effect with that component.
        var statusQuery = EntityQueryEnumerator<PassiveDamageComponent, StatusEffectComponent>();
        while (statusQuery.MoveNext(out var uid, out var passiveDamage, out var statusEffect))
        {
            // It damages the owner of the status effect, not the status effect itself.
            var owner = statusEffect.AppliedTo;

            if (owner == null
                || !statusEffect.Applied
                || !_damageableQuery.TryComp(owner, out var damageable)
                || !_mobStateQuery.TryComp(owner, out var mobState))
            {
                continue;
            }
            TryProcessPassiveDamage(passiveDamage, curTime, uid, owner.Value, mobState, damageable);
        }
    }

    /// <summary>
    /// This just processes every attempt to deal the passive damage.
    /// </summary>
    private void TryProcessPassiveDamage(PassiveDamageComponent passiveDamage,
        TimeSpan curTime,
        EntityUid componentHolder,
        EntityUid affectedEntity,
        MobStateComponent mobState,
        DamageableComponent damageable)
    {
        // Make sure they're up for a damage tick
        if (passiveDamage.NextDamage > curTime)
            return;

        // Set the next time they can take damage
        passiveDamage.NextDamage = curTime + passiveDamage.Interval;
        Dirty(componentHolder, passiveDamage);

        // Damage them
        if (!passiveDamage.AllowedStates.Contains(mobState.CurrentState))
            return;

        float multiplier = 1;

        if (passiveDamage.StateMultipliers.TryGetValue(mobState.CurrentState, out var stateMultiplier))
            multiplier = stateMultiplier;

        _damageable.ChangeDamage((affectedEntity, damageable), passiveDamage.Damage * multiplier, true, false);
    }
}
