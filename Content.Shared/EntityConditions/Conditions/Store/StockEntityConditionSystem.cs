using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.EntityConditions.Conditions.Store;

/// <summary>
/// Handles <see cref="StockCondition"/>.
/// </summary>
public sealed partial class StockEntityConditionSystem : EntityConditionSystem<StoreComponent, StockCondition>
{
    protected override void Condition(Entity<StoreComponent> ent, ref EntityConditionEvent<StockCondition> args)
    {
        if (args.Condition.Id == null)
        {
            // This is not a problem for gameplay, however it may lead to mistakes during development.
            DebugTools.Assert($"{nameof(StockCondition)} failed to assign an {nameof(ListingPrototype)} ID automatically. Specify the listing ID in YAML explicitly.");
            args.Result = true;
            return;
        }

        var amount = int.MaxValue;
        foreach (var listing in ent.Comp.FullListingsCatalog)
        {
            if (listing.ID != args.Condition.Id)
                continue;

            amount = listing.PurchaseAmount;
            break;
        }

        args.Result = amount < args.Condition.Stock;
    }
}

/// <summary>
/// Returns true if a specified listing in the target store
/// was bought fewer times than the total available purchases.
/// </summary>
public sealed partial class StockCondition : EntityConditionBase<StockCondition>, IListingCondition
{
    /// <inheritdoc/>
    [DataField]
    public ProtoId<ListingPrototype>? Id { get; set; }

    /// <summary>
    /// The amount of times this listing can be purchased.
    /// </summary>
    [DataField(required: true)]
    public int Stock;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return Id == null
            ? string.Empty
            : Loc.GetString("entity-condition-guidebook-stock-condition",
            ("name", prototype.Index(Id).Name ?? Id),
            ("stock", Stock));
    }
}
