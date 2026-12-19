using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Utility;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Simple damage model which has one damage tracker for the whole entity.
/// </summary>
public sealed partial class InjurableSystem : DamageModelSystemBase<InjurableComponent>
{
    public readonly static DamageModel Model = DamageModel.Injurable;

    protected override void OnDamageDealt(Entity<InjurableComponent> ent, ref DamageDealtEvent args)
    {
        var damageDone = new DamageSpecifier();
        var damageable = DamageableQuery.Comp(ent);

        damageDone.DamageDict.EnsureCapacity(args.Damage.DamageDict.Count);

        var dict = damageable.Damage.DamageDict;
        foreach (var (type, value) in args.Damage.DamageDict)
        {
            if (!Damageable.SupportsType(ent.Comp.DamageContainer, type))
                continue;

            var oldValue = dict.GetValueOrDefault(type);
            var newValue = FixedPoint2.Max(FixedPoint2.Zero, oldValue + value);
            if (newValue == oldValue)
                continue;

            dict[type] = newValue;
            damageDone.DamageDict[type] = newValue - oldValue;
        }

        if (!damageDone.Empty)
            Damageable.OnEntityDamageChanged((ent, damageable), damageDone, args.InterruptsDoAfters, args.Origin);
    }

    protected override void OnClearAllDamage(Entity<InjurableComponent> ent, ref ClearAllDamageEvent args)
    {
        if ((args.Model & Model) == 0)
            return;

        Damageable.SetAllDamage(ent.Owner, FixedPoint2.Zero);
    }

    protected override void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByEvent args)
    {
        if ((args.Model & Model) == 0)
            return;

        args = args with { CanDamage = args.CanDamage || Damageable.SupportsType(ent.Comp.DamageContainer, args.Type) };
    }

    protected override void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByContainerEvent args)
    {
        if ((args.Model & Model) == 0)
            return;

        args = args with { CanDamage = args.CanDamage || ent.Comp.DamageContainer != null && args.Containers.Contains(ent.Comp.DamageContainer.Value) };
    }

    protected override void OnGetDamageModel(Entity<InjurableComponent> ent, ref GetDamageModelEvent args)
    {
        DebugTools.Assert(args.Model == DamageModel.None, $"Multiple damage models found on {ent.ToString()}");

        args = args with { Model = Model };
    }

    protected override void CopyDamageableComponent(Entity<InjurableComponent> source, ref DamageModelCloningEvent args)
    {
        if ((args.Model & Model) == 0)
            return;

        var cloneComp = EnsureComp<InjurableComponent>(args.CloneUid);
        cloneComp.DamageContainer = source.Comp.DamageContainer;
        cloneComp.PainDamageGroups = source.Comp.PainDamageGroups;
        cloneComp.HealthIcons = source.Comp.HealthIcons;
        cloneComp.RottingIcon = source.Comp.RottingIcon;

        Dirty(args.CloneUid, cloneComp);
    }
}
