using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.Body.Systems;

public sealed partial class BleedOnDamageSystem : IBloodLossSystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    [Dependency] private EntityQuery<BloodstreamComponent> _bloodQuery = default!;

    public static readonly EntProtoId Bloodloss = "StatusEffectBloodloss";

    [SubscribeLocalEvent]
    private void OnDamageDealt(Entity<BleedOnDamageComponent> ent, ref DamageDealtEvent args)
    {
        // The incoming state from the server raises a DamageDealtEvent as well.
        // But the changes to the bloodstream have also been dirtied,
        // so we prevent applying them twice.
        if (_timing.ApplyingState)
            return;

        if (!args.AnyPositive)
            return;

        // TODO probably cache this or something. humans get hurt a lot
        if (!ProtoMan.Resolve(ent.Comp.DamageBleedModifiers, out var modifiers))
            return;

        if (!_bloodQuery.TryComp(ent, out var bloodstream))
            return;

        // some reagents may deal and heal different damage types in the same tick, which means DamageIncreased will be true
        // but we only want to consider the dealt damage when causing bleeding
        var damage = DamageSpecifier.GetPositive(args.Damage);
        var bloodloss = DamageSpecifier.ApplyModifierSet(damage, modifiers);

        if (bloodloss.Empty)
            return;

        // Does the calculation of how much bleed rate should be added/removed, then applies it
        var oldBleedAmount = bloodstream.BleedAmount;
        var total = bloodloss.GetTotal();
        var totalFloat = total.Float();
        _bloodstream.TryModifyBleedAmount((ent.Owner, bloodstream), totalFloat);

        // Critical hit. Causes target to lose blood, using the bleed rate modifier of the weapon, currently divided by 5
        // The crit chance is currently the bleed rate modifier divided by 25.
        // Higher damage weapons have a higher chance to crit!

        // Use both the receiver and the damage causing entity for the seed so that we have different results for multiple attacks in the same tick
        var prob = Math.Clamp(totalFloat / 25, 0, 1);
        if (totalFloat > 0 && SharedRandomExtensions.PredictedProb(_timing, prob, GetNetEntity(ent), GetNetEntity(args.Origin)))
        {
            _bloodstream.TryBleedOut((ent.Owner, bloodstream), total / 5);
            _audio.PlayPredicted(ent.Comp.InstantBloodSound, ent, args.Origin);
        }

        // Heat damage will cauterize, causing the bleed rate to be reduced.
        else if (totalFloat <= ent.Comp.BloodHealedSoundThreshold && oldBleedAmount > 0)
        {
            // Magically, this damage has healed some bleeding, likely
            // because it's burn damage that cauterized their wounds.

            // We'll play a special sound and popup for feedback.
            // Only the burned entity can see the popup.
            _popup.PopupEntity(Loc.GetString("bloodstream-component-wounds-cauterized"), ent, ent, PopupType.Medium);
            _audio.PlayPredicted(ent.Comp.BloodHealedSound, ent, args.Origin);
        }
    }

    [SubscribeLocalEvent]
    private void OnTickModifyBleedEvent(Entity<BleedOnDamageComponent> ent, ref TickModifyBleedEvent args)
    {
        _bloodstream.TryModifyBleedAmount(ent.Owner, - args.BleedReductionAmount * ent.Comp.BleedReductionAmount);
    }

    [SubscribeLocalEvent]
    private void OnModifyBleedEvent(Entity<BleedOnDamageComponent> ent, ref ModifyBleedEvent args)
    {
        if (!_bloodQuery.TryComp(ent, out var bloodstream))
            return;

        bloodstream.BleedAmount += args.Amount;
    }

    [SubscribeLocalEvent]
    private void TickBleedDamage(Entity<BleedOnDamageComponent> ent, ref TickBleedDamage args)
    {
        // deal bloodloss damage if their blood level is below a threshold.
        var bloodPercentage = _bloodstream.GetBloodLevel((ent.Owner, args.Bloodstream));
        if (bloodPercentage < ent.Comp.BloodlossThreshold)
        {
            // bloodloss damage is based on the base value, and modified by how low your blood level is.
            var amt = ent.Comp.BloodlossDamage / (0.1f + bloodPercentage);

            _damageableSystem.TryChangeDamage(ent.Owner, amt, ignoreResistances: false, interruptsDoAfters: false);

            // Apply dizziness as a symptom of bloodloss.
            // The effect is applied in a way that it will never be cleared without being healthy.
            // Multiplying by 2 is arbitrary but works for this case, it just prevents the time from running out
            _status.TrySetStatusEffectDuration(ent.Owner, Bloodloss);
        }
        else
        {
            // If they're healthy, we'll try and heal some bloodloss instead.
            _damageableSystem.TryChangeDamage(ent.Owner, ent.Comp.BloodlossHealDamage * bloodPercentage, ignoreResistances: true, interruptsDoAfters: false);

            _status.TryRemoveStatusEffect(ent.Owner, Bloodloss);
        }
    }

    public void CopyBleedableComponent(Entity<BleedOnDamageComponent?> source, EntityUid target)
    {
        if (!Resolve(source, ref source.Comp))
            return;

        // We don't create the component before adding it here.
        // This is because it causes the initialization to get a bit fucky together with ChangeBloodReagent.
        // The reagents won't actually change unless we do it this way.
        // The DNA and stuff is updated by themselves anyway.
        // BleedAmount is excluded on purpose. There is no point in cloning how much someone is bleeding at the moment.
        var cloneComp = EnsureComp<BleedOnDamageComponent>(target);
        cloneComp.BleedReductionAmount = source.Comp.BleedReductionAmount;
        cloneComp.BloodlossDamage = source.Comp.BloodlossDamage;
        cloneComp.BloodlossHealDamage = source.Comp.BloodlossHealDamage;
        cloneComp.BloodlossThreshold = source.Comp.BloodlossThreshold;
        cloneComp.InstantBloodSound =  source.Comp.InstantBloodSound;
        cloneComp.BloodHealedSound = source.Comp.BloodHealedSound;
        cloneComp.BloodHealedSoundThreshold = source.Comp.BloodHealedSoundThreshold;

        Dirty(target, cloneComp);
    }
}
