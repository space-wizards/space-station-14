using Content.Shared.Actions;
using Content.Shared.Actions.Events;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Stealth.Components;
using Content.Shared.Toggleable;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem
{
    [Dependency] private SharedActionsSystem _action = default!;

    [SubscribeLocalEvent]
    private void OnItemToggled(Entity<TogglableStealthComponent> ent, ref ItemToggledEvent args)
    {
        if (!ent.Comp.ItemToggle)
            return;

        if (!TryComp<StealthComponent>(ent, out var stealth))
            return;

        SetEnabled(ent, args.Activated, stealth);
    }

    [SubscribeLocalEvent]
    private void OnToggleAction(Entity<TogglableStealthComponent> ent, ref ToggleActionEvent args)
    {
        if (!ent.Comp.ActionToggle)
            return;

        if (!TryComp<StealthComponent>(ent, out var stealth))
            return;

        _action.SetToggled(args.Action.Owner, !args.Action.Comp.Toggled);
        SetEnabled(ent, args.Action.Comp.Toggled, stealth);

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnActionToggled(Entity<TogglableStealthComponent> ent, ref ActionToggledEvent args)
    {
        if (!ent.Comp.ActionToggle || !args.Activated)
            return;

        if (!TryComp<StealthComponent>(ent, out var stealth))
            return;

        SetEnabled(ent, false, stealth);
    }
}
