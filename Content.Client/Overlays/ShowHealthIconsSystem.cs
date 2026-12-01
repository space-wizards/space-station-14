using Content.Shared.Atmos.Rotting;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Overlays;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Damage.Components;
using Content.Shared._Offbrand.Wounds; // Offbrand
using Content.Shared.Mobs; // Offbrand

namespace Content.Client.Overlays;

/// <summary>
/// Shows a healthy icon on mobs.
/// </summary>
public sealed partial class ShowHealthIconsSystem : EquipmentHudSystem<ShowHealthIconsComponent>
{
    [ViewVariables]
    public HashSet<string> DamageContainers = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InjurableComponent, GetStatusIconsEvent>(OnGetStatusIconsEvent);
        SubscribeLocalEvent<BrainDamageThresholdsComponent, GetStatusIconsEvent>(OnGetStatusIconsEvent); // Offbrand
        SubscribeLocalEvent<ShowHealthIconsComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    protected override void UpdateInternal(RefreshEquipmentHudEvent<ShowHealthIconsComponent> component)
    {
        base.UpdateInternal(component);

        DamageContainers.Clear();
        foreach (var comp in component.Components)
        {
            foreach (var damageContainerId in comp.DamageContainers)
            {
                DamageContainers.Add(damageContainerId);
            }
        }
    }

    protected override void DeactivateInternal()
    {
        base.DeactivateInternal();

        DamageContainers.Clear();
    }

    private void OnHandleState(Entity<ShowHealthIconsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshOverlay();
    }

    private void OnGetStatusIconsEvent(Entity<InjurableComponent> entity, ref GetStatusIconsEvent args)
    {
        if (!IsActive)
            return;

        var healthIcons = DecideHealthIcons(entity);

        args.StatusIcons.AddRange(healthIcons);
    }

    // Begin Offbrand
    private void OnGetStatusIconsEvent(Entity<BrainDamageThresholdsComponent> ent, ref GetStatusIconsEvent args)
    {
        if (!IsActive)
            return;

        var healthIcons = DecideBrainHealthIcons(ent);
        args.StatusIcons.AddRange(healthIcons);
    }

    private List<StatusIconPrototype> DecideBrainHealthIcons(Entity<BrainDamageThresholdsComponent> ent)
    {
        if (ent.Comp.CurrentState == MobState.Dead)
        {
            return new() { _prototypeMan.Index(ent.Comp.DeadIcon) };
        }

        var current = ent.Comp.DisplayDamage;
        var max = ent.Comp.DisplayMaxDamage;

        if (ent.Comp.CurrentState == MobState.Critical || ent.Comp.DisplayOxygen == 0)
        {
            var amount = ent.Comp.CriticalDamageIcons.Count;
            var idx = Math.Clamp((int)Math.Floor(amount - (amount / max.Double()) * current.Double()), 0, amount-1);
            return new() { _prototypeMan.Index(ent.Comp.CriticalDamageIcons[idx]) };
        }
        else
        {
            var amount = ent.Comp.AliveDamageIcons.Count;
            var idx = Math.Clamp((int)Math.Floor(amount - (amount / max.Double()) * current.Double()), 0, amount-1);
            return new() { _prototypeMan.Index(ent.Comp.AliveDamageIcons[idx]) };
        }
    }
    // End Offbrand

    // Begin Offbrand
    private void OnGetStatusIconsEvent(Entity<BrainDamageThresholdsComponent> ent, ref GetStatusIconsEvent args)
    {
        if (!IsActive)
            return;

        var healthIcons = DecideBrainHealthIcons(ent);
        args.StatusIcons.AddRange(healthIcons);
    }

    private List<StatusIconPrototype> DecideBrainHealthIcons(Entity<BrainDamageThresholdsComponent> ent)
    {
        if (ent.Comp.CurrentState == MobState.Dead)
        {
            return new() { _prototypeMan.Index(ent.Comp.DeadIcon) };
        }

        var current = ent.Comp.DisplayDamage;
        var max = ent.Comp.DisplayMaxDamage;

        if (ent.Comp.CurrentState == MobState.Critical || ent.Comp.DisplayOxygen == 0)
        {
            var amount = ent.Comp.CriticalDamageIcons.Count;
            var idx = Math.Clamp((int)Math.Floor(amount - (amount / max.Double()) * current.Double()), 0, amount-1);
            return new() { _prototypeMan.Index(ent.Comp.CriticalDamageIcons[idx]) };
        }
        else
        {
            var amount = ent.Comp.AliveDamageIcons.Count;
            var idx = Math.Clamp((int)Math.Floor(amount - (amount / max.Double()) * current.Double()), 0, amount-1);
            return new() { _prototypeMan.Index(ent.Comp.AliveDamageIcons[idx]) };
        }
    }
    // End Offbrand

    private IReadOnlyList<StatusIconPrototype> DecideHealthIcons(Entity<InjurableComponent> entity)
    {
        var injurableComp = entity.Comp;

        if (injurableComp.DamageContainer == null ||
            !DamageContainers.Contains(injurableComp.DamageContainer))
        {
            return Array.Empty<StatusIconPrototype>();
        }

        var result = new List<StatusIconPrototype>();

        // Here you could check health status, diseases, mind status, etc. and pick a good icon, or multiple depending on whatever.
        if (injurableComp?.DamageContainer == "Biological")
        {
            if (TryComp<MobStateComponent>(entity, out var state))
            {
                // Since there is no MobState for a rotting mob, we have to deal with this case first.
                if (HasComp<RottingComponent>(entity) && ProtoMan.Resolve(injurableComp.RottingIcon, out var rottingIcon))
                    result.Add(rottingIcon);
                else if (injurableComp.HealthIcons.TryGetValue(state.CurrentState, out var value) && ProtoMan.Resolve(value, out var icon))
                    result.Add(icon);
            }
        }

        return result;
    }
}
