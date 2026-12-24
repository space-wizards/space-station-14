using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Components.Triggers;

namespace Content.Shared.StatusEffectNew;

/// <summary>
/// Handler for <see cref="TriggerOnApplyStatusEffectComponent"/>.
/// </summary>
public sealed partial class TriggerOnApplyStatusEffectSystem : TriggerOnXSystem
{
    /// <summary> Activates triggers according to <see cref="BaseTriggerOnXComponent.KeyOut"/> set. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<TriggerOnApplyStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        Trigger.Trigger(ent.Owner, args.Target, ent.Comp.KeyOut);
    }
}
