using Content.Shared.Body;
using Content.Shared.Inventory;
using Content.Shared.Magic;
using Content.Shared.Magic.Components;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Generic;

public sealed partial class WizRobesRequirementConditionSystem : EntityConditionSystem<InventoryComponent, WizardRobesCondition>
{
    [Dependency] private SharedMagicSystem _magic = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    protected override void Condition(Entity<InventoryComponent> entity, ref EntityConditionEvent<WizardRobesCondition> args)
    {
        if (!args.Condition.RequiresRobes)
        {
            args.Result = true;
            return;
        }

        var hasReqs = true;

        var enumerator = _inventory.GetSlotEnumerator(entity.Owner, SlotFlags.OUTERCLOTHING | SlotFlags.HEAD);
        while (enumerator.MoveNext(out var containerSlot))
        {
            if (containerSlot.ContainedEntity is { } item)
            {
                hasReqs = HasComp<WizardClothesComponent>(item);
                args.Result = true;
            }
            else
                hasReqs = false;

            if (!hasReqs)
            {
                args.Result = false;
                break;
            }
        }

        if (!hasReqs)
        {
            _popup.PopupEntity(Loc.GetString("spell-requirements-failed"), entity.Owner, entity.Owner);
        }
    }
}

/// <summary>
/// Check to see if the person is wearing things with the wizard clothes component
/// </summary>
public sealed partial class WizardRobesCondition : EntityConditionBase<WizardRobesCondition>
{
    [DataField(required: true)]
    public bool RequiresRobes;

    /// <summary>
    ///
    /// </summary>
    [DataField]
    public LocId? GuidebookDescription;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return GuidebookDescription is { } locId ? Loc.GetString(locId) : string.Empty;
    }
}

