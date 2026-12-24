using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// Handler for <see cref="TriggerOnRemoveStatusEffectComponent"/>.
/// </summary>
public sealed partial class TriggerOnRemoveStatusEffectSystem : TriggerOnXSystem
{
    /// <summary> Activates triggers according to <see cref="BaseTriggerOnXComponent.KeyOut"/> set. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<TriggerOnRemoveStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        Trigger.Trigger(ent.Owner, args.Target, ent.Comp.KeyOut);
    }
}
