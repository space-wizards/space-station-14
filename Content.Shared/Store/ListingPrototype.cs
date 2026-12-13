using System.Linq;
using Content.Shared.EntityConditions;
using Content.Shared.FixedPoint;
using Content.Shared.Store.Components;
using Content.Shared.StoreDiscount.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;
// ReSharper disable NonReadonlyMemberInGetHashCode

namespace Content.Shared.Store;

/// <summary>
///     Data object for a store listing.
///     Contains static data about how either a listing from a prototype,
///     or a custom listing which was added explicitly to a store.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class ListingData : IEquatable<ListingData>, IRobustCloneable<ListingData>
{
    public ListingData()
    {
    }

    public ListingData(ListingData other) : this(
        other.Name,
        other.DiscountCategory,
        other.Description,
        other.Conditions,
        other.Icon,
        other.Priority,
        other.ProductEntity,
        other.ProductComponents,
        other.ProductAction,
        other.ProductUpgradeId,
        other.ProductEvent,
        other.RaiseProductEventOnUser,
        other.DefaultCategories,
        other.Cost,
        other.RestockTime,
        other.DiscountDownTo,
        other.DisableRefund,
        other.ApplyToMob
    )
    {

    }

    public ListingData(
        string? name,
        ProtoId<DiscountCategoryPrototype>? discountCategory,
        string? description,
        ListingConditionEntry[]? conditions,
        SpriteSpecifier? icon,
        int priority,
        EntProtoId? productEntity,
        EntProtoId? productComponents,
        EntProtoId? productAction,
        ProtoId<ListingPrototype>? productUpgradeId,
        object? productEvent,
        bool raiseProductEventOnUser,
        IReadOnlySet<ProtoId<StoreCategoryPrototype>> categories,
        IReadOnlyDictionary<ProtoId<CurrencyPrototype>, FixedPoint2> originalCost,
        TimeSpan restockTime,
        Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> dataDiscountDownTo,
        bool disableRefund,
        bool applyToMob
    )
    {
        Name = name;
        DiscountCategory = discountCategory;
        Description = description;
        Conditions = conditions?.ToArray();
        Icon = icon;
        Priority = priority;
        ProductEntity = productEntity;
        ProductComponents = productComponents;
        ProductAction = productAction;
        ProductUpgradeId = productUpgradeId;
        ProductEvent = productEvent;
        RaiseProductEventOnUser = raiseProductEventOnUser;
        Categories = new HashSet<ProtoId<StoreCategoryPrototype>>(categories);
        Cost = originalCost;
        RestockTime = restockTime;
        DiscountDownTo = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>(dataDiscountDownTo);
        DisableRefund = disableRefund;
        ApplyToMob = applyToMob;
    }

    /// <summary>
    /// The name of the listing. If empty, uses the entity's name (if present)
    /// </summary>
    [DataField]
    public string? Name { get; private set; }

    /// <summary>
    /// Discount category for listing item. This marker describes chance of how often will item be discounted.
    /// </summary>
    [DataField]
    public ProtoId<DiscountCategoryPrototype>? DiscountCategory { get; private set; }

    /// <summary>
    /// The description of the listing. If empty, uses the entity's description (if present)
    /// </summary>
    [DataField]
    public string? Description { get; private set; }

    /// <summary>
    /// The default categories that this listing applies to. Used for filtering a listing for a store.
    /// </summary>
    [ViewVariables]
    [Access(typeof(StoreListing), Other = AccessPermissions.None)]
    public IReadOnlySet<ProtoId<StoreCategoryPrototype>> DefaultCategories => Categories;

    [DataField]
    // ReSharper disable once InconsistentNaming
    private HashSet<ProtoId<StoreCategoryPrototype>> Categories = new();

    /// <summary>
    /// The original cost of the listing. FixedPoint2 represents the amount of that currency.
    /// This fields should not be used for getting actual cost of item, as there could be
    /// cost modifiers (due to discounts or surplus). Use Cost property on derived class instead.
    /// </summary>
    [DataField]
    public IReadOnlyDictionary<ProtoId<CurrencyPrototype>, FixedPoint2> Cost { get; private set; } = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>();

    /// <summary>
    /// Specific customizable conditions that determine whether or not the listing can be purchased.
    /// </summary>
    [NonSerialized]
    [DataField(serverOnly: true)]
    public ListingConditionEntry[]? Conditions;

    /// <summary>
    /// The icon for the listing. If null, uses the icon for the entity or action.
    /// </summary>
    [DataField]
    public SpriteSpecifier? Icon { get; private set; }

    /// <summary>
    /// The priority for what order the listings will show up in on the menu.
    /// </summary>
    [DataField]
    public int Priority { get; private set; }

    /// <summary>
    /// A dummy entity containing the components to be added to the buyer if the listing is bought.
    /// </summary>
    /// <remarks>
    /// We use an EntProtoId rather than a ComponentRegistry to keep ListingData equatable.
    /// </remarks>
    [DataField]
    public EntProtoId? ProductComponents { get; private set; }

    /// <summary>
    /// The entity that is given when the listing is purchased.
    /// </summary>
    [DataField]
    public EntProtoId? ProductEntity { get; private set; }

    /// <summary>
    /// The action that is given when the listing is purchased.
    /// </summary>
    [DataField]
    public EntProtoId? ProductAction { get; private set; }

    /// <summary>
    /// The listing ID of the related upgrade listing. Can be used to link a <see cref="ProductAction"/> to an
    /// upgrade or to use standalone as an upgrade
    /// </summary>
    [DataField]
    public ProtoId<ListingPrototype>? ProductUpgradeId { get; private set; }

    /// <summary>
    /// The event that is broadcast when the listing is purchased.
    /// </summary>
    [DataField]
    public object? ProductEvent { get; private set; }

    [DataField]
    public bool RaiseProductEventOnUser { get; private set; }

    /// <summary>
    /// Used to delay purchase of some items.
    /// </summary>
    [DataField]
    public TimeSpan RestockTime { get; private set; } = TimeSpan.Zero;

    /// <summary>
    /// Options for discount - from max amount down to how much item costs can be cut by discount, absolute value.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> DiscountDownTo { get; private set; } = new();

    /// <summary>
    /// Whether to disable refunding for the store when the listing is purchased from it.
    /// </summary>
    [DataField]
    public bool DisableRefund { get; private set; }

    /// <summary>
    /// Whether to apply the store listing to the player mob rather than the player mind.
    /// </summary>
    [DataField]
    public bool ApplyToMob { get; private set; }

    public bool Equals(ListingData? listing)
    {
        if (listing == null)
            return false;

        //simple conditions
        if (Priority != listing.Priority ||
            Name != listing.Name ||
            Description != listing.Description ||
            ProductEntity != listing.ProductEntity ||
            ProductComponents != listing.ProductComponents ||
            ProductAction != listing.ProductAction ||
            ProductEvent?.GetType() != listing.ProductEvent?.GetType() ||
            RestockTime != listing.RestockTime ||
            DisableRefund != listing.DisableRefund ||
            ApplyToMob != listing.ApplyToMob)
            return false;

        if (Icon != null && !Icon.Equals(listing.Icon))
            return false;

        // more complicated conditions that eat perf. these don't really matter
        // as much because you will very rarely have to check these.
        if (!DefaultCategories.OrderBy(x => x).SequenceEqual(listing.DefaultCategories.OrderBy(x => x)))
            return false;

        if (!Cost.OrderBy(x => x).SequenceEqual(listing.Cost.OrderBy(x => x)))
            return false;

        if (Conditions != null && listing.Conditions != null &&
            Conditions.SequenceEqual(listing.Conditions))
            return false;

        return true;
    }

    // TODO ideally cloning the whole listing during serialization should not happen as it's too slow,
    // but it requires nested delta states which aren't in RT yet. Yeah.
    public ListingData Clone()
    {
        return new ListingData(Name,
            DiscountCategory,
            Description,
            Conditions,
            Icon,
            Priority,
            ProductEntity,
            ProductComponents,
            ProductAction,
            ProductUpgradeId,
            ProductEvent,
            RaiseProductEventOnUser,
            DefaultCategories,
            Cost,
            RestockTime,
            DiscountDownTo,
            DisableRefund,
            ApplyToMob);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as ListingData);
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(Categories);
        hashCode.Add(Conditions);
        hashCode.Add(Name);
        hashCode.Add(DiscountCategory);
        hashCode.Add(Description);
        hashCode.Add(Cost);
        hashCode.Add(Icon);
        hashCode.Add(Priority);
        hashCode.Add(ProductComponents);
        hashCode.Add(ProductEntity);
        hashCode.Add(ProductAction);
        hashCode.Add(ProductUpgradeId);
        hashCode.Add(ProductEvent);
        hashCode.Add(RaiseProductEventOnUser);
        hashCode.Add(RestockTime);
        hashCode.Add(DiscountDownTo);
        hashCode.Add(DisableRefund);
        hashCode.Add(ApplyToMob);
        return hashCode.ToHashCode();
    }
}

/// <summary>
///     Defines a set item listing that is available in a store.
/// </summary>
[Prototype]
public sealed partial class ListingPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; }

    [IncludeDataField]
    public ListingData Data;

    [ViewVariables]
    public ListingId ListingId;

    public void AssignId(int id)
    {
        ListingId = new ListingId(id);
    }
}

/// <summary>
/// Wrapper around <see cref="ListingData"/> that enables controller and centralized cost modification.
/// Contains dynamic data that can be modified at any time.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public partial struct StoreListing : IEquatable<StoreListing>, IRobustCloneable<StoreListing>
{
    /// <summary>
    /// ID linked to the listing.
    /// </summary>
    [DataField]
    public ListingId ListingId { get; private set; }

    /// <summary>
    /// Custom data assigned to the listing.
    /// Null if the listing was created from a prototype.
    /// </summary>
    [DataField]
    public ListingData? CustomData;

    /// <summary>
    /// Prototype ID of the listing if it was based of a prototype.
    /// Null if this is a custom listing.
    /// </summary>
    [DataField]
    public ProtoId<ListingPrototype>? ListingProtoId;

    /// <summary>
    /// Cached listing data obtained either from a prototype or from custom data.
    /// </summary>
    [ViewVariables]
    public ListingData Data = default!;

    /// <summary>
    /// Tracks how many times this listing was purchased.
    /// </summary>
    [DataField]
    public int PurchaseAmount;

    /// <summary>
    /// Keeps track of the current action entity this is tied to, for action upgrades
    /// </summary>
    [DataField]
    [NonSerialized]
    public EntityUid? ProductActionEntity;

    /// <summary>
    /// A set of custom categories applied to this listing.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<StoreCategoryPrototype>>? CustomCategories;

    /// <summary>
    /// Cached cost of the listing.
    /// </summary>
    private Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>? _costModified;

    /// <summary>
    /// Map of values, by which calculated cost should be modified, with modification sourceId.
    /// Instead of modifying this field - use <see cref="RemoveCostModifier"/> and <see cref="AddCostModifier"/>
    /// when possible.
    /// </summary>
    [DataField]
    public Dictionary<string, Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>> CostModifiersBySourceId = new();

    /// <summary>
    /// If true, this entry is visible in a store, but isn't available for purchasing.
    /// </summary>
    [DataField]
    public bool Locked = false;

    public StoreListing(ListingPrototype proto)
    {
        ListingId = proto.ListingId;
        ListingProtoId = proto.ID;
        Data = proto.Data;
    }

    public StoreListing(ListingId listingId, ListingData customData)
    {
        DebugTools.Assert(listingId.IsCustom, "Tried to create a custom store listing with an ID that is reserved for prototypes (a positive integer).");
        ListingId = listingId;
        CustomData = customData.Clone();
        Data = customData;
    }

    public StoreListing(
        ListingId listingId,
        ProtoId<ListingPrototype>? id,
        ListingData? customData,
        ListingData data,
        EntityUid? productActionEntity,
        int purchaseAmount,
        Dictionary<string, Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>> costModifiersBySourceId)
    {
        ListingId = listingId;
        ListingProtoId = id;
        CustomData = customData;
        Data = data;
        ProductActionEntity = productActionEntity;
        PurchaseAmount = purchaseAmount;
        CostModifiersBySourceId = costModifiersBySourceId;
    }

    public StoreListing Clone()
    {
        var listing = new StoreListing(ListingId, ListingProtoId, CustomData, Data, ProductActionEntity, PurchaseAmount, CostModifiersBySourceId);
        listing.EnsureModifiers();
        return listing;
    }

    /// <summary> Marker, if cost of listing item have any modifiers. </summary>
    public bool IsCostModified => CostModifiersBySourceId.Count > 0;

    /// <summary> Cost of listing item after applying all available modifiers. </summary>
    public IReadOnlyDictionary<ProtoId<CurrencyPrototype>, FixedPoint2> Cost
    {
        get
        {
            if (!IsCostModified)
                return Data.Cost;

            if (_costModified != null)
                return _costModified;

            _costModified = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>();
            ApplyAllModifiers(_costModified);
            return _costModified;
        }
    }

    /// <summary> Add map with currencies and value by which cost should be modified when final value is calculated. </summary>
    /// <param name="modifierSourceId">Id of modifier source. Can be used for removing modifier later.</param>
    /// <param name="modifiers">Values for cost modification.</param>
    public void AddCostModifier(string modifierSourceId, Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> modifiers)
    {
        CostModifiersBySourceId.TryAdd(modifierSourceId, modifiers);
        _costModified ??= new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>();
        ApplyAllModifiers(_costModified);
    }

    /// <summary> Remove cost modifier with passed sourceId. </summary>
    public void RemoveCostModifier(string modifierSourceId)
    {
        CostModifiersBySourceId.Remove(modifierSourceId);
        if (_costModified != null)
        {
            ApplyAllModifiers(_costModified);
        }
    }

    /// <summary> Check if listing item can be bought with passed balance. </summary>
    public bool CanBuyWith(Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> balance)
    {
        foreach (var (currency, amount) in Cost)
        {
            if (!balance.TryGetValue(currency, out var value))
                return false;

            if (value < amount)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets percent of reduced/increased cost that modifiers give respective to <see cref="ListingData.Cost"/>.
    /// Percent values are numbers between 0 and 1.
    /// </summary>
    public IReadOnlyDictionary<ProtoId<CurrencyPrototype>, float> GetModifiersSummaryRelative()
    {
        var modifiersSummaryAbsoluteValues = CostModifiersBySourceId.Aggregate(
            new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>(),
            (accumulator, x) =>
            {
                foreach (var (currency, amount) in x.Value)
                {
                    accumulator.TryGetValue(currency, out var accumulatedAmount);
                    accumulator[currency] = accumulatedAmount + amount;
                }

                return accumulator;
            }
        );
        var relativeModifiedPercent = new Dictionary<ProtoId<CurrencyPrototype>, float>();
        foreach (var (currency, discountAmount) in modifiersSummaryAbsoluteValues)
        {
            if (Data.Cost.TryGetValue(currency, out var originalAmount))
            {
                var discountPercent = (float)discountAmount.Value / originalAmount.Value;
                relativeModifiedPercent.Add(currency, discountPercent);
            }
        }

        return relativeModifiedPercent;

    }

    private void ApplyAllModifiers(Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> dict)
    {
        dict.Clear();

        foreach (var (id, cost) in Data.Cost)
        {
            dict.Add(id, cost);
        }

        foreach (var (_, modifier) in CostModifiersBySourceId)
        {
            ApplyModifier(dict, modifier);
        }
    }

    private void EnsureModifiers()
    {
        if (!IsCostModified)
            return;

        _costModified ??= new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>();
        ApplyAllModifiers(_costModified);
    }

    private void ApplyModifier(
        Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> applyTo,
        IReadOnlyDictionary<ProtoId<CurrencyPrototype>, FixedPoint2> modifier
    )
    {
        foreach (var (currency, modifyBy) in modifier)
        {
            if (!applyTo.TryGetValue(currency, out var currentAmount))
                continue;

            var modifiedAmount = currentAmount + modifyBy;
            if (modifiedAmount < 0)
            {
                modifiedAmount = 0;
                // no negative cost allowed
            }
            applyTo[currency] = modifiedAmount;
        }
    }

    /// <summary>
    /// Adds the category to the custom categories set.
    /// </summary>
    /// <param name="category">The category to add.</param>
    /// <returns>True if the category was added successfully, false if it was already applied.</returns>
    public bool TryAddCategory(ProtoId<StoreCategoryPrototype> category)
    {
        CustomCategories ??= [];
        return CustomCategories.Add(category);
    }

    /// <summary>
    /// Removes the category from the custom categories set.
    /// Doesn't affect the prototype-added categories.
    /// </summary>
    /// <param name="category">The category to remove.</param>
    /// <returns>True if the category was removed successfully.</returns>
    public bool TryRemoveCategory(ProtoId<StoreCategoryPrototype> category)
    {
        return CustomCategories != null && CustomCategories.Remove(category);
    }

    /// <summary>
    /// Checks that the listing is in a certain category.
    /// </summary>
    /// <param name="category">The category to check.</param>
    /// <returns>True if the category is contained either by the prototype or in the custom set, otherwise false.</returns>
    public bool HasCategory(ProtoId<StoreCategoryPrototype> category)
    {
        return Data.DefaultCategories.Contains(category) || CustomCategories != null && CustomCategories.Contains(category);
    }

    /// <summary>
    /// Returns all categories of this listing, both prototype and custom ones.
    /// </summary>
    public IEnumerable<ProtoId<StoreCategoryPrototype>> GetCategories()
    {
        foreach (var category in Data.DefaultCategories)
        {
            yield return category;
        }

        if (CustomCategories == null)
            yield break;

        foreach (var category in CustomCategories)
        {
            yield return category;
        }
    }

    public bool Equals(StoreListing other)
    {
        return Data.Equals(other.Data);
    }

    public override bool Equals(object? obj)
    {
        return obj is StoreListing listing && Equals(listing);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Data, PurchaseAmount, ProductActionEntity, _costModified, CostModifiersBySourceId, Locked);
    }

    // Makes the listings readable via VV
    public override string ToString()
    {
        return $"{ListingId} - {Data.Name}";
    }

    public static bool operator ==(StoreListing left, StoreListing right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(StoreListing left, StoreListing right)
    {
        return !(left == right);
    }
}

/// <summary>
///     Defines set of rules for category of discounts -
///     how <see cref="StoreDiscountComponent"/> will be filled by respective system.
/// </summary>
[Prototype]
public sealed partial class DiscountCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Weight that sets chance to roll discount of that category.
    /// </summary>
    [DataField]
    public int Weight { get; private set; }

    /// <summary>
    /// Maximum amount of items that are allowed to be picked from this category.
    /// </summary>
    [DataField]
    public int? MaxItems { get; private set; }
}

/// <summary>
/// An entry of the listing condition checks.
/// </summary>
[DataDefinition]
public readonly partial record struct ListingConditionEntry
{
    /// <summary>
    /// The condition to check on the target entity.
    /// </summary>
    [DataField(required: true)]
    public readonly EntityCondition Check;

    /// <summary>
    /// A target to run the check on.
    /// </summary>
    [DataField(required: true)] // Marked as required for prototype clarity
    public readonly ListingConditionTarget Target;

    /// <summary>
    /// If true, then this condition will cause the listing to be locked
    /// instead of disappearing from the shop UI.
    /// </summary>
    [DataField]
    public readonly bool Lock;
}

public enum ListingConditionTarget : byte
{
    Buyer,
    Mind,
    Store,
}

/// <summary>
/// An <see cref="EntityCondition"/> that checks over a specific listing prototype.
/// Set automatically during <see cref="StoreComponent"/> condition checking if null.
/// </summary>
/// <remarks>
/// This exists just to reduce YAML boilerplate at a very small runtime performance cost.
/// </remarks>
public interface IListingCondition
{
    /// <summary>
    /// ID of the listing to check.
    /// </summary>
    ListingId? Id { get; set; }
}

/// <summary>
/// Represents a listing stored in a <see cref="StoreComponent"/>.
/// Positive values are for prototypes, negative values are for custom listings.
/// Allows for faster dictionary indexing and prevents custom listings
/// from overlapping with prototypes.
/// </summary>
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct ListingId(int Id)
{
    public bool IsCustom => Id < 0;
}
