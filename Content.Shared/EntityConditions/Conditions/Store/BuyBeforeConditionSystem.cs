using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityConditions.Conditions.Store;

/// <summary>
/// Handles <see cref="BuyBeforeCondition"/>.
/// </summary>
public sealed partial class BuyBeforeConditionSystem : EntityConditionSystem<StoreComponent, BuyBeforeCondition>
{
    protected override void Condition(Entity<StoreComponent> ent, ref EntityConditionEvent<BuyBeforeCondition> args)
    {
        if (args.Condition.Blacklist != null)
        {
            foreach (var blacklistListing in args.Condition.Blacklist)
            {
                var id = ProtoMan.Index(blacklistListing).ListingId;
                if (ent.Comp.FullListingsCatalog.TryGetValue(id, out var listing)
                    && listing.PurchaseAmount > 0)
                    return;
            }
        }

        if (args.Condition.Whitelist != null)
        {
            foreach (var requiredListing in args.Condition.Whitelist)
            {
                var id = ProtoMan.Index(requiredListing).ListingId;
                if (ent.Comp.FullListingsCatalog.TryGetValue(id, out var listing)
                    && listing.PurchaseAmount > 0)
                {
                    args.Result = true;
                    return;
                }
            }
        }

        args.Result = true;
    }
}

public sealed partial class BuyBeforeCondition : EntityConditionBase<BuyBeforeCondition>
{
    /// <summary>
    ///     Required listing(s) needed to purchase before this listing is available
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ListingPrototype>>? Whitelist;

    /// <summary>
    ///     Listing(s) that if bought, block this purchase, if any.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ListingPrototype>>? Blacklist;

    public override string EntityConditionGuidebookText(IPrototypeManager prototype)
    {
        return ""; // TODO
    }
}
