using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Stealth.Components;

namespace Content.Shared.Stealth;

public abstract partial class StealthSystem
{
    [SubscribeLocalEvent]
    private void OnItemToggled(Entity<TogglableStealthComponent> ent, ref ItemToggledEvent args)
    {
        if (!ent.Comp.ItemToggle)
            return;

        if (!TryComp<StealthComponent>(ent, out var stealth))
            return;

        SetEnabled(ent, args.Activated, stealth);
    }
}
