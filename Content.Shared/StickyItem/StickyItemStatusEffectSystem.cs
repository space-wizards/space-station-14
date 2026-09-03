using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Containers;

namespace Content.Shared.StickyItem;

public sealed partial class StickyItemStatusEffectSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnRemovedAttempt(Entity<StickyItemStatusEffectComponent> ent, ref StatusEffectRelayedEvent<ContainerGettingRemovedAttemptEvent> args)
    {
        var ev = new GluedEffectAttemptEvent();
        RaiseLocalEvent(Transform(args.AppliedTo).ParentUid, ref ev);

        if (ev.Cancelled)
            return;

        // The owner isn't immune to glue
        args.Args.Cancel();
        _popup.PopupEntity(Loc.GetString(ent.Comp.FailedAttempt, ("item", args.AppliedTo)), args.AppliedTo);
    }

    [SubscribeLocalEvent]
    private void OnGluedEffectAttemptEvent(Entity<GluedImmuneComponent> entity, ref GluedEffectAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnGluedEffectAttemptEvent(Entity<GluedImmuneComponent> entity, ref InventoryRelayedEvent<GluedEffectAttemptEvent> args)
    {
        OnGluedEffectAttemptEvent(entity, ref args.Args);
    }
}
