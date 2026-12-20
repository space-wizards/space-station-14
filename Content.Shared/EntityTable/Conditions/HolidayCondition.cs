using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Holiday;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityTable.Conditions;

/// <summary>
/// Condition that checks whether its a given holiday.
/// </summary>
public sealed partial class HolidayCondition : EntityTableCondition
{
    /// <summary>
    /// The holiday prototype ID to check.
    /// Holiday prototypes are server-only, so this is a plain string rather than a ProtoId.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<HolidayPrototype> Holiday = string.Empty;

    /// <inheritdoc />
    protected override bool EvaluateImplementation(EntityTableSelector root,
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        return entMan.System<SharedHolidaySystem>().IsCurrentlyHoliday(Holiday);
    }
}
