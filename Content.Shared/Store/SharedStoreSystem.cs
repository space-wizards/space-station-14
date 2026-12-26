using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.EntityConditions;
using Content.Shared.FixedPoint;
using Content.Shared.Implants;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Store.Components;
using Content.Shared.Store.Events;
using Robust.Shared.Collections;
using Robust.Shared.Prototypes;

namespace Content.Shared.Store;

/// <summary>
/// Manages general interactions with a store and different entities,
/// getting listings for stores, and interfacing with the store UI.
/// </summary>
public abstract partial class SharedStoreSystem : EntitySystem
{
    [Dependency] protected SharedMindSystem Mind = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedStackSystem Stack = default!;
    [Dependency] protected SharedUserInterfaceSystem UI = default!;
    [Dependency] private SharedEntityConditionsSystem _conditions = default!;

    [Dependency] protected EntityQuery<StoreComponent> StoreQuery = default!;
    [Dependency] protected EntityQuery<RemoteStoreComponent> RemoteStoreQuery = default!;

    private readonly List<StoreListing> _cache = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CurrencyComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<RemoteStoreComponent, GetStoreEvent>(OnGetStore);
        SubscribeLocalEvent<RemoteStoreComponent, ImplantRelayEvent<GetStoreEvent>>((x, ref y) =>
        {
            var ev = y.Args;
            OnGetStore(x, ref ev);
            y.Args = ev;
        });
        SubscribeLocalEvent<RemoteStoreComponent, ImplantRelayEvent<CurrencyInsertAttemptEvent>>(OnImplantInsertAttempt);
        SubscribeLocalEvent<StoreComponent, IntrinsicStoreActionEvent>(OnIntrinsicStoreAction);

        RegisterListings();
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<ListingPrototype>())
            return;

        PreserveTileIds();
    }

    private void OnGetStore(Entity<RemoteStoreComponent> entity, ref GetStoreEvent args)
    {
        if (args.Handled)
            return;

        if (!StoreQuery.TryComp(entity.Comp.Store, out var store))
            return;

        args.Store = (entity.Comp.Store.Value, store);
    }

    private void OnImplantInsertAttempt(Entity<RemoteStoreComponent> implant, ref ImplantRelayEvent<CurrencyInsertAttemptEvent> args)
    {
        var ev = args.Args;

        // Only allow insertion if the person implanted is doing the action.
        if (ev.User == ev.Target)
            ev.TargetOverride = implant;
        else
            ev.Cancel();

        args.Args = ev;
    }

    private void OnAfterInteract(EntityUid uid, CurrencyComponent component, AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryGetStore(target, out var store))
            return;

        var ev = new CurrencyInsertAttemptEvent(args.User, target, args.Used, store.Value.Comp);
        RaiseLocalEvent(target, ev);
        if (ev.Cancelled)
            return;

        if (!TryAddCurrency((uid, component), (store.Value, store.Value.Comp)))
            return;

        args.Handled = true;
        var msg = Loc.GetString("store-currency-inserted", ("used", args.Used), ("target", ev.TargetOverride ?? target));
        Popup.PopupEntity(msg, target, args.User);
    }

    /// <summary>
    /// Attempts to find a store connected to this entity.
    /// First checking for a <see cref="StoreComponent"/> on this entity,
    /// then checking for a <see cref="RemoteStoreComponent"/> to find a remotely connected store.
    /// </summary>
    /// <param name="entity">Entity we're checking for an attached store on</param>
    /// <param name="store">Store entity we're returning.</param>
    /// <returns>True if a store was found.</returns>
    public bool TryGetStore(EntityUid entity, [NotNullWhen(true)] out Entity<StoreComponent>? store)
    {
        store = GetStore(entity);
        return store != null;
    }

    /// <summary>
    /// Attempts to find a store connected to this entity.
    /// First checking for a <see cref="StoreComponent"/> on this entity,
    /// then checking for a <see cref="RemoteStoreComponent"/> to find a remotely connected store.
    /// </summary>
    /// <param name="entity">Entity we're checking for an attached store on</param>
    /// <returns>The store entity and component if found.</returns>
    public Entity<StoreComponent>? GetStore(EntityUid entity)
    {
        if (StoreQuery.TryComp(entity, out var storeComp))
            return (entity, storeComp);

        var ev = new GetStoreEvent();
        RaiseLocalEvent(entity, ref ev);
        return ev.Store;
    }

    /// <summary>
    /// Attempts to find a remote store connected to this entity.
    /// Checking for a <see cref="RemoteStoreComponent"/> with an attached store entity.
    /// </summary>
    /// <param name="entity">Entity we're checking for an attached store on</param>
    /// <returns>The store entity and component if found.</returns>
    public Entity<StoreComponent>? GetRemoteStore(Entity<RemoteStoreComponent?> entity)
    {
        if (RemoteStoreQuery.Resolve(entity, ref entity.Comp)
            && entity.Comp.Store != null
            && StoreQuery.TryComp(entity.Comp.Store, out var storeComp))
            return (entity.Comp.Store.Value, storeComp);

        return null;
    }

    public void SetRemoteStore(Entity<RemoteStoreComponent?> entity, EntityUid? store)
    {
        if (!RemoteStoreQuery.Resolve(entity, ref entity.Comp))
            return;

        entity.Comp.Store = store;
    }

        /// <summary>
    /// Gets the value from an entity's currency component.
    /// Scales with stacks.
    /// </summary>
    /// <remarks>
    /// If this result is intended to be used with <see cref="TryAddCurrency(Robust.Shared.GameObjects.Entity{Shared.Store.Components.CurrencyComponent?},Robust.Shared.GameObjects.Entity{Content.Shared.Store.Components.StoreComponent?})"/>,
    /// consider using <see cref="TryAddCurrency(Robust.Shared.GameObjects.Entity{Shared.Store.Components.CurrencyComponent?},Robust.Shared.GameObjects.Entity{Content.Shared.Store.Components.StoreComponent?})"/> instead to ensure that the currency is consumed in the process.
    /// </remarks>
    /// <param name="uid"></param>
    /// <param name="component"></param>
    /// <returns>The value of the currency</returns>
    public Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> GetCurrencyValue(EntityUid uid, CurrencyComponent component)
    {
        var amount = EntityManager.GetComponentOrNull<StackComponent>(uid)?.Count ?? 1;
        return component.Price.ToDictionary(v => v.Key, p => p.Value * amount);
    }

    /// <summary>
    /// Tries to add a currency to a store's balance. Note that if successful, this will consume the currency in the process.
    /// </summary>
    public bool TryAddCurrency(Entity<CurrencyComponent?> currency, Entity<StoreComponent?> store)
    {
        if (!Resolve(currency.Owner, ref currency.Comp))
            return false;

        if (!Resolve(store.Owner, ref store.Comp))
            return false;

        var value = currency.Comp.Price;
        if (TryComp(currency.Owner, out StackComponent? stack) && stack.Count != 1)
        {
            value = currency.Comp.Price
                .ToDictionary(v => v.Key, p => p.Value * stack.Count);
        }

        if (!TryAddCurrency(value, store, store.Comp))
            return false;

        // Avoid having the currency accidentally be re-used. E.g., if multiple clients try to use the currency in the
        // same tick
        currency.Comp.Price.Clear();
        if (stack != null)
            Stack.SetCount((currency.Owner, stack), 0);

        QueueDel(currency);
        return true;
    }

    /// <summary>
    /// Tries to add a currency to a store's balance
    /// </summary>
    /// <param name="currency">The value to add to the store</param>
    /// <param name="uid"></param>
    /// <param name="store">The store to add it to</param>
    /// <returns>Whether or not the currency was succesfully added</returns>
    public bool TryAddCurrency(Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> currency, EntityUid uid, StoreComponent? store = null)
    {
        if (!Resolve(uid, ref store))
            return false;

        //verify these before values are modified
        foreach (var type in currency)
        {
            if (!store.CurrencyWhitelist.Contains(type.Key))
                return false;
        }

        // test if this needs to be cancelled
        var ev = new StoreCurrencyChangedEvent()
        {
            Changes = currency
        };

        RaiseLocalEvent(uid, ev);

        if (ev.Cancelled)
            return true;

        foreach (var type in currency)
        {
            if (!store.Balance.TryAdd(type.Key, type.Value))
                store.Balance[type.Key] += type.Value;
        }

        DirtyField(uid, store, nameof(StoreComponent.Balance));
        UpdateUserInterface(null, uid, store);
        return true;
    }

    private void OnIntrinsicStoreAction(Entity<StoreComponent> ent, ref IntrinsicStoreActionEvent args)
    {
        ToggleUi(args.Performer, ent.Owner, ent.Comp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateGenerator(frameTime);
    }

    private readonly Dictionary<ListingId, string> _listings = new();

    private readonly Dictionary<string, ListingId> _reverseListings = new();

    private void RegisterListings()
    {
        if (_listings.Count > 0)
            return;

        var prototypeList = new ValueList<ListingPrototype>();
        foreach (var tileDef in ProtoMan.EnumeratePrototypes<ListingPrototype>())
        {
            prototypeList.Add(tileDef);
        }

        // Sort ordinal to ensure tile IDs are deterministic and match between client and server.
        prototypeList.Sort((a, b) => string.Compare(a.ID, b.ID, StringComparison.Ordinal));

        for (var i = 1; i < prototypeList.Count; i++)
        {
            var tileDef = prototypeList[i];
            _listings.Add(new ListingId(i), tileDef.ID);
            _reverseListings.Add(tileDef.ID, new ListingId(i));
            tileDef.AssignId(i);
        }
    }

    private void PreserveTileIds()
    {
        // TileDefinitionManager does not re-register definitions on prototype reload. Preserve the IDs assigned during
        // initial registration so reloaded tile prototypes continue to match map chunk tile IDs.
        foreach (var def in ProtoMan.EnumeratePrototypes<ListingPrototype>())
        {
            if (TryGetListing(def.ID, out var registered))
                def.AssignId(registered.Value.Id);
        }
    }

    public bool TryGetListing(ProtoId<ListingPrototype> id, [NotNullWhen(true)] out ListingId? listingId)
    {
        var result = _reverseListings.TryGetValue(id, out var castId);
        listingId = castId;
        return result;
    }

    public bool TryGetListing(ListingId listingId, [NotNullWhen(true)] out ListingPrototype? proto)
    {
        if (_listings.TryGetValue(listingId, out var castId))
        {
            proto = ProtoMan.Index<ListingPrototype>(castId);
            return true;
        }

        proto = null;
        return false;
    }

    /// <summary>
    /// Ensures that a listing is allocated in <see cref="StoreComponent"/>.
    /// Used for proper buying pipeline setup.
    /// </summary>
    public bool TryEnsureListing(
        Entity<StoreComponent> ent,
        ListingId listingId,
        [NotNullWhen(true)] out StoreListing? listing)
    {
        listing = null;
        if (ent.Comp.ModifiedListings.TryGetValue(listingId, out var foundListing))
        {
            listing = foundListing;
            return true;
        }

        if (!TryGetListing(listingId, out var proto))
            return false; // Custom listings can't be created, only added manually

        listing = new StoreListing(proto);
        ent.Comp.ModifiedListings.Add(listingId, listing.Value);
        return true;
    }

    /// <summary>
    /// Ensures that a listing is allocated in <see cref="StoreComponent"/>.
    /// Call this if you want to modify a listing,
    /// and then set it back to the store dictionary after you're done.
    /// </summary>
    public bool TryEnsureListing(
        Entity<StoreComponent> ent,
        ProtoId<ListingPrototype> listingId,
        [NotNullWhen(true)] out StoreListing? listing)
    {
        return TryEnsureListing(ent, ProtoMan.Index(listingId).ListingId, out listing);
    }

    /// <summary>
    ///     Disables refunds for this store.
    /// </summary>
    public void DisableRefund(EntityUid store, StoreComponent? component = null)
    {
        if (!Resolve(store, ref component))
            return;

        component.RefundAllowed = false;
    }

    /// <summary>
    ///     Sets the refund ability for this store.
    /// </summary>
    public void SetRefund(Entity<StoreComponent?> store, bool value)
    {
        if (!Resolve(store.Owner, ref store.Comp))
            return;

        store.Comp.RefundAllowed = value;
    }
}

[ByRefEvent]
public record struct GetStoreEvent
{
    public readonly bool Handled => Store != null;
    public Entity<StoreComponent>? Store;
}

public sealed class CurrencyInsertAttemptEvent : CancellableEntityEventArgs
{
    public readonly EntityUid User;
    public readonly EntityUid Target;
    public readonly EntityUid Used;
    public readonly StoreComponent Store;

    // An optional override for the "Target" of this interaction, used to change the name that pops up!
    public EntityUid? TargetOverride;

    public CurrencyInsertAttemptEvent(EntityUid user, EntityUid target, EntityUid used, StoreComponent store)
    {
        User = user;
        Target = target;
        Used = used;
        Store = store;
    }
}

/// <summary>
/// Raised when someone tries to change the amount of currency in a store.
/// If this is cancelled, the currency will be considered "consumed" and <see cref="TryAddCurrency"/> will not return false.
/// </summary>
public sealed class StoreCurrencyChangedEvent : CancellableEntityEventArgs
{
    /// <summary>
    ///  Currency changes that are attempted
    /// </summary>
    public Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> Changes = new();
}
