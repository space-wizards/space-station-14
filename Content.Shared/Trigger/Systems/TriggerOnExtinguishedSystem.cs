using Content.Shared.Atmos;
using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.Trigger.Systems;

public sealed partial class TriggerOnExtinguishedSystem : TriggerOnXSystem
{
    [SubscribeLocalEvent]
    private void OnExtinguished(Entity<TriggerOnExtinguishedComponent> ent, ref ExtinguishedEvent args)
    {
        Trigger.Trigger(ent.Owner, null, ent.Comp.KeyOut, predicted: false);
    }
}
