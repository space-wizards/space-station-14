using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Utility;

namespace Content.Shared.Damage.Systems;

public sealed partial class InjurableSystem
{
    [SubscribeLocalEvent]
    private void OnDamageDealt(Entity<InjurableComponent> ent, ref DamageDealtEvent args)
    {
        var damageDone = new DamageSpecifier();

        damageDone.DamageDict.EnsureCapacity(args.Damage.DamageDict.Count);

        var dict = args.Damageable.Damage.DamageDict;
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
            _damageable.OnEntityDamageChanged((ent, args.Damageable), damageDone, args.InterruptsDoAfters, args.Origin);
    }

    [SubscribeLocalEvent]
    private void OnClearAllDamage(Entity<InjurableComponent> ent, ref ClearAllDamageEvent args)
    {
        _damageable.SetAllDamage(ent.Owner, FixedPoint2.Zero);
    }

    [SubscribeLocalEvent]
    private void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByEvent args)
    {
        args.CanDamage = _damageable.SupportsType(ent.Comp.DamageContainer, args.Type) ? true : args.CanDamage;
    }

    [SubscribeLocalEvent]
    private void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByContainerEvent args)
    {
        args.CanDamage = (ent.Comp.DamageContainer != null && args.Containers.Contains(ent.Comp.DamageContainer.Value)) ? true : args.CanDamage;
    }

    [SubscribeLocalEvent]
    private void OnGetDamageModel(Entity<InjurableComponent> ent, ref GetDamageModelEvent args)
    {
        DebugTools.Assert(args.Model == DamageModel.None, $"Multiple damage models found on {ent.ToString()}");

        args.Model = DamageModel.Injurable;
    }

    [SubscribeLocalEvent]
    public void CopyBleedableComponent(Entity<InjurableComponent> source, ref DamageModelCloningEvent args)
    {
        var cloneComp = EnsureComp<InjurableComponent>(args.CloneUid);
        cloneComp.DamageContainer = source.Comp.DamageContainer;
        cloneComp.PainDamageGroups = source.Comp.PainDamageGroups;
        cloneComp.HealthIcons = source.Comp.HealthIcons;
        cloneComp.RottingIcon = source.Comp.RottingIcon;

        Dirty(args.CloneUid, cloneComp);
    }
}
