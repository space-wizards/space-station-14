using System.Diagnostics;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;

namespace Content.Shared.Damage.Systems;

public sealed partial class InjurableSystem
{
    [SubscribeLocalEvent]
    private void OnDamageDealt(Entity<InjurableComponent> ent, ref DamageDealtEvent args)
    {
        if (!_damageableQuery.TryGetComponent(ent, out var damageable))
            return;

        var damageDone = new DamageSpecifier();

        damageDone.DamageDict.EnsureCapacity(args.Damage.DamageDict.Count);

        var dict = damageable.Damage.DamageDict;
        foreach (var (type, value) in args.Damage.DamageDict)
        {
            if (!_damageable.SupportsType(ent.Comp.DamageContainer, type))
                continue;

            var oldValue = dict.GetValueOrDefault(type);
            var newValue = FixedPoint2.Max(FixedPoint2.Zero, oldValue + value);
            if (newValue == oldValue)
                continue;

            dict[type] = newValue;
            damageDone.DamageDict[type] = newValue - oldValue;
        }

        if (!damageDone.Empty)
            _damageable.OnEntityDamageChanged((ent, damageable), damageDone, args.InterruptsDoAfters, args.Origin);
    }

    [SubscribeLocalEvent]
    private void OnClearAllDamage(Entity<InjurableComponent> ent, ref ClearAllDamageEvent args)
    {
        _damageable.SetAllDamage(ent.Owner, FixedPoint2.Zero);
    }

    /// <summary>
    /// Returns whether the entity can be damaged by the given type of damage
    /// </summary>
    [SubscribeLocalEvent]
    public void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByEvent args)
    {
        args.CanDamage = _damageable.SupportsType(ent.Comp.DamageContainer, args.Type) ? true : args.CanDamage;
    }

    /// <summary>
    /// Returns whether the entity can be damaged by the given type of damage
    /// </summary>
    [SubscribeLocalEvent]
    public void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByContainerEvent args)
    {
        args.CanDamage = (ent.Comp.DamageContainer != null && args.Containers.Contains(ent.Comp.DamageContainer.Value)) ? true : args.CanDamage;
    }

    /// <summary>
    /// Returns whether the entity can be damaged by the given type of damage
    /// </summary>
    [SubscribeLocalEvent]
    public void OnGetDamageModel(Entity<InjurableComponent> ent, ref GetDamageModelEvent args)
    {
        Debug.Assert(args.Model != DamageModel.None, $"Multiple damage models are being used at the same time for {ent}");

        args.Model = DamageModel.Injurable;
    }
}
