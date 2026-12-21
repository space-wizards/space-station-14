using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Simple damage model which has one damage tracker for the whole entity.
/// </summary>
public sealed partial class InjurableSystem : DamageModelSystemBase<InjurableComponent>
{
    private static readonly ProtoId<DamageModelPrototype> ModelId = "Injurable"; // for validation

    /// <inheritdoc/>
    public override ProtoId<DamageModelPrototype> SystemModel => ModelId;

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    protected override void OnClearAllDamage(Entity<InjurableComponent> ent, ref ClearAllDamageEvent args)
    {
        if (!args.Model.Contains(SystemModel))
            return;

        Damageable.SetAllDamage(ent.Owner, FixedPoint2.Zero);
    }

    /// <inheritdoc/>
    protected override void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByEvent args)
    {
        if (!args.Model.Contains(SystemModel))
            return;

        args = args with { CanDamage = args.CanDamage || Damageable.SupportsType(ent.Comp.DamageContainer, args.Type) };
    }

    protected override void CanBeDamagedBy(Entity<InjurableComponent> ent, ref GetCanBeDamagedByContainerEvent args)
    {
        if (!args.Model.Contains(SystemModel))
            return;

        args = args with { CanDamage = args.CanDamage || ent.Comp.DamageContainer == null || args.Containers.Contains(ent.Comp.DamageContainer.Value) };
    }

    /// <inheritdoc/>
    protected override void CopyDamageableComponent(Entity<InjurableComponent> source, ref DamageModelCloningEvent args)
    {
        if (!args.Model.Contains(SystemModel))
            return;

        var cloneComp = EnsureComp<InjurableComponent>(args.CloneUid);
        cloneComp.DamageContainer = source.Comp.DamageContainer;
        cloneComp.PainDamageGroups = source.Comp.PainDamageGroups;
        cloneComp.HealthIcons = source.Comp.HealthIcons;
        cloneComp.RottingIcon = source.Comp.RottingIcon;

        Dirty(args.CloneUid, cloneComp);
    }
}
