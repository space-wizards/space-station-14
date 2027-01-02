using Content.Shared.Atmos;
using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.Trigger.Systems;

public sealed partial class TriggerOnIgnitedSystem : TriggerOnXSystem
{
    [SubscribeLocalEvent]
    private void OnIgnited(Entity<TriggerOnIgnitedComponent> ent, ref IgnitedEvent args)
    {
        Trigger.Trigger(ent.Owner, null, ent.Comp.KeyOut, predicted: false);
    }
}
