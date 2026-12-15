using Content.Shared.Body.Components;

namespace Content.Shared.Body.Events;

/// <summary>
/// Raised on an entity before they bleed to modify the amount.
/// </summary>
/// <param name="BleedAmount">The amount of blood the entity will lose.</param>
/// <param name="BleedReductionAmount">The amount of bleed reduction that will happen.</param>
[ByRefEvent]
public record struct BleedModifierEvent(float BleedAmount, float BleedReductionAmount);

[ByRefEvent]
public record struct TickModifyBleedEvent(float BleedReductionAmount);

[ByRefEvent]
public record struct ModifyBleedEvent(float Amount);

[ByRefEvent]
public record struct TickBleedDamage(BloodstreamComponent Bloodstream);

[ByRefEvent]
public record struct BloodStreamCloningEvent(EntityUid CloneUid);

[ByRefEvent]
public record struct ClearBleedingEvent(BloodstreamComponent Bloodstream);
