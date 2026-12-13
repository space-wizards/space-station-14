using Content.Shared.Mind;
using Content.Shared.Store.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared.Store;


public abstract partial class SharedStoreSystem
{
    /// <summary>
    /// Gets all listings from a prototype.
    /// </summary>
    /// <returns>All the listings</returns>
    public List<StoreListing> GetAllListings()
    {
        var clones = new List<StoreListing>(ProtoMan.Count<ListingPrototype>());
        foreach (var prototype in ProtoMan.EnumeratePrototypes<ListingPrototype>())
        {
            clones.Add(new StoreListing(prototype));
        }

        return clones;
    }

    /// <summary>
    /// Adds a listing from an Id to a store
    /// </summary>
    /// <param name="ent">The store to add the listing to</param>
    /// <param name="listingId">The id of the listing</param>
    /// <returns>Whether or not the listing was added successfully</returns>
    public void AddListing(Entity<StoreComponent> ent, ProtoId<ListingPrototype> listingId)
    {
        var proto = ProtoMan.Index(listingId);
        AddListing(ent, proto.ListingId, proto.Data);
    }

    /// <summary>
    /// Adds a listing to a store
    /// </summary>
    /// <param name="ent">The store to add the listing to</param>
    /// <param name="id"></param>
    /// <param name="data"></param>
    /// <returns>Whether or not the listing was add successfully</returns>
    public void AddListing(Entity<StoreComponent> ent, ListingId id, ListingData data)
    {
        ent.Comp.ModifiedListings.Add(id, new StoreListing(id, data));
    }

    /// <summary>
    /// Gets the available listings for a store
    /// </summary>
    /// <param name="buyer">Either the account owner, user, or an inanimate object (e.g., surplus bundle)</param>
    /// <param name="store"></param>
    /// <param name="component">The store the listings are coming from.</param>
    /// <returns>The available listings.</returns>
    public Dictionary<ListingId, StoreListing> GetAvailableListings(EntityUid? buyer, EntityUid store, StoreComponent component)
    {
        return GetAvailableListings(buyer, GetAllListings(), component.Categories, store);
    }

    /// <summary>
    /// Gets the available listings for a user given an overall set of listings and categories to filter by.
    /// </summary>
    /// <param name="buyer">Either the account owner, user, or an inanimate object (e.g., surplus bundle)</param>
    /// <param name="listings">All of the listings that are available. If null, will just get all listings from the prototypes.</param>
    /// <param name="categories">What categories to filter by.</param>
    /// <param name="storeEntity">The physial entity of the store.</param>
    /// <returns>The available listings.</returns>
    public Dictionary<ListingId, StoreListing> GetAvailableListings(
        EntityUid? buyer,
        IReadOnlyCollection<StoreListing>? listings,
        HashSet<ProtoId<StoreCategoryPrototype>> categories,
        EntityUid storeEntity
    )
    {
        listings ??= GetAllListings();

        var dict = new Dictionary<ListingId, StoreListing>();
        foreach (var listingMods in listings)
        {
            var listing = listingMods;
            if (!ListingHasCategory(listing, categories))
                continue;

            var locked = false;

            if (listing.Data.Conditions != null
                && !CheckListing(buyer, storeEntity, listing.ListingId, listing.Data.Conditions, out locked))
                continue;

            listing.Locked = locked;
            dict.Add(listingMods.ListingId, listing);
        }

        return dict;
    }

    /// <summary>
    /// Checks that a store listing can be bought by a user in a store.
    /// </summary>
    /// <param name="buyer">The user to check the listings against.</param>
    /// <param name="store">The store that owns the listings.</param>
    /// <param name="listingId">ID of the target listing.</param>
    /// <param name="conditions">Conditions that will be checked.</param>
    /// <param name="locked">
    /// If true, the listing shouldn't be available for sale,
    /// but can be seen by the user if the method returns true.
    /// </param>
    /// <returns>True if the listing can be seen in the store.</returns>
    public bool CheckListing(
        EntityUid? buyer,
        EntityUid store,
        ListingId listingId,
        ListingConditionEntry[] conditions,
        out bool locked)
    {
        locked = false;
        var failed = false;

        foreach (var condition in conditions)
        {
            if (condition.Check is IListingCondition { Id: null } listingCondition)
                listingCondition.Id = listingId;

            var target = condition.Target switch
            {
                ListingConditionTarget.Buyer => buyer,
                ListingConditionTarget.Mind => GetBuyerMind(buyer),
                ListingConditionTarget.Store => store,
                _ => throw new ArgumentOutOfRangeException(),
            };

            if (target != null
                && _conditions.TryCondition(target.Value, condition.Check))
                continue;

            if (condition.Lock)
                locked = true;
            else
                failed = true;

            break;
        }

        return !failed;
    }

    protected bool TryGetTarget(ListingConditionTarget target, EntityUid buyer, EntityUid store)
    {

    }

    /// <summary>
    /// Returns the entity's mind entity, if it has one, to be used for listing conditions.
    /// If it doesn't have one, or is a mind entity already, it returns itself.
    /// </summary>
    /// <param name="buyer">The buying entity.</param>
    public EntityUid? GetBuyerMind(EntityUid? buyer)
    {
        if (buyer == null)
            return null;

        if (!HasComp<MindComponent>(buyer) && Mind.TryGetMind(buyer.Value, out var buyerMind, out _))
            return buyerMind;

        return buyer;
    }

    /// <summary>
    /// Checks if a listing appears in a list of given categories
    /// </summary>
    /// <param name="listing">The listing itself.</param>
    /// <param name="categories">The categories to check through.</param>
    /// <returns>If the listing was present in one of the categories.</returns>
    public bool ListingHasCategory(StoreListing listing, HashSet<ProtoId<StoreCategoryPrototype>> categories)
    {
        foreach (var cat in categories)
        {
            if (listing.HasCategory(cat))
                return true;
        }
        return false;
    }
}
