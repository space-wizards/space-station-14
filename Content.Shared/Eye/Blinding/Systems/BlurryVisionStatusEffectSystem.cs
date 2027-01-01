using Content.Shared.Eye.Blinding.Components;
using Content.Shared.StatusEffectNew;

namespace Content.Shared.Eye.Blinding.Systems;

/// <summary>
/// System for applying blurry vision effect based on having status effect.
/// <seealso cref="BlurryVisionStatusEffectComponent"/>
/// </summary>
public sealed partial class BlurryVisionStatusEffectSystem : EntitySystem
{
    [Dependency] private BlurryVisionSystem _blurryVision = default!;

    /// <summary> Forces updates for blur on vision. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        _blurryVision.UpdateBlurMagnitude(args.Target);
    }

    /// <summary> Forces updates for blur on vision. </summary>
    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _blurryVision.UpdateBlurMagnitude(args.Target);
    }

    /// <summary> Appends values for blur vision. </summary>
    [SubscribeLocalEvent]
    private void OnGetBlur(Entity<BlurryVisionStatusEffectComponent> ent, ref StatusEffectRelayedEvent<GetBlurEvent> args)
    {
        args.Args.Blur += ent.Comp.Blur;
        args.Args.CorrectionPower *= ent.Comp.CorrectionPower;
    }
}
