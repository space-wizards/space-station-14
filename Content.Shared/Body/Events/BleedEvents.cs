using Content.Shared.Body.Components;

namespace Content.Shared.Body.Events;

/// <summary>
/// Raised on an entity before they bleed to modify the amount.
/// Listeners to this event should only affect it multiplicity.
/// </summary>
/// <param name="BleedAmount">The amount of blood the entity will lose.</param>
/// <param name="BleedReductionAmount">The amount of bleed reduction that will happen.</param>
[ByRefEvent]
public record struct BleedModifierEvent(float BleedAmount, float BleedReductionAmount);

/// <summary>
/// Raised on an entity when ticking bleeding for changing bleed levels.
/// i.e. each blood tick the amount of bleeding will change by some amount.
/// This should be listened to by bleeding models.
/// </summary>
/// <param name="BleedReductionAmount"> Modifier with a base of 1 from <see cref="BleedModifierEvent.BleedReductionAmount"> </param>
[ByRefEvent]
public record struct TickModifyBleedEvent(float BleedReductionAmount);

/// <summary>
/// Raised on an entity when trying to modify bleed amounts.
/// Some bleeding models may want to may apply reductions in bleeding to specific organs instead of evenly.
/// This should be listened to by bleeding models.
/// </summary>
/// <param name="Amount"> The change in bleed amount. </param>
[ByRefEvent]
public record struct ModifyBleedEvent(float Amount);

/// <summary>
/// Raised each bleed tick on an entity when damage from bleeding should be applied.
/// This should be listened to by bleeding models.
/// </summary>
/// <param name="Bloodstream"> <see cref="BloodstreamComponent"> </param>
[ByRefEvent]
public record struct TickBleedDamage(BloodstreamComponent Bloodstream);

/// <summary>
/// Raised during <see cref="BloodstreamSystem.CopyComponent"> for coping bodies.
/// Raised on the entity the components are being copied from
/// Inflicted damage should not be copied.
/// This should be listened to by bleeding models.
/// </summary>
/// <param name="CloneUid"> The target being cloned onto </param>
[ByRefEvent]
public record struct BloodStreamCloningEvent(EntityUid CloneUid);

/// <summary>
/// Raised on an entity to clear its bleeding/
/// This should be listened to by bleeding models.
/// </summary>
/// <param name="Bloodstream"> <see cref="BloodstreamComponent"> </param>
[ByRefEvent]
public record struct ClearBleedingEvent(BloodstreamComponent Bloodstream);
