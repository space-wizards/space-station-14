using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Shared.Mindshield;
using Content.Server.Stack;
using Content.Server.Store.Components;
using Content.Shared.Actions;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.NPC.Systems;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;

namespace Content.Server.Store.Systems;

public sealed partial class StoreSystem
{
    [Dependency] private IAdminLogManager _admin = default!;
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private ActionUpgradeSystem _actionUpgrade = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    private void InitializeUi()
    {
        SubscribeLocalEvent<StoreComponent, StoreRequestUpdateInterfaceMessage>(OnRequestUpdate);
        SubscribeLocalEvent<StoreComponent, StoreBuyListingMessage>(OnBuyRequest);
        SubscribeLocalEvent<StoreComponent, StoreRequestWithdrawMessage>(OnRequestWithdraw);
        SubscribeLocalEvent<StoreComponent, StoreRequestRefundMessage>(OnRequestRefund);
        SubscribeLocalEvent<StoreComponent, RefundEntityDeletedEvent>(OnRefundEntityDeleted);
        SubscribeLocalEvent<RemoteStoreComponent, StoreRequestUpdateInterfaceMessage>((e, c, ev) =>
            RemoteStoreRelay((e, c), ev));
        SubscribeLocalEvent<RemoteStoreComponent, StoreBuyListingMessage>((e, c, ev) =>
            RemoteStoreRelay((e, c), ev));
        SubscribeLocalEvent<RemoteStoreComponent, StoreRequestWithdrawMessage>((e, c, ev) =>
            RemoteStoreRelay((e, c), ev));
        SubscribeLocalEvent<RemoteStoreComponent, StoreRequestRefundMessage>((e, c, ev) =>
            RemoteStoreRelay((e, c), ev));
        SubscribeLocalEvent<RemoteStoreComponent, RefundEntityDeletedEvent>((e, c, ev) =>
            RemoteStoreRelay((e, c), ev));
    }

    private void OnRefundEntityDeleted(Entity<StoreComponent> ent, ref RefundEntityDeletedEvent args)
    {
        ent.Comp.BoughtEntities.Remove(args.Uid);
    }

    private void RemoteStoreRelay(Entity<RemoteStoreComponent> entity, object ev)
    {
        if (entity.Comp.Store == null || !TryComp<StoreComponent>(entity.Comp.Store, out var store))
            return;

        RaiseLocalEvent(entity.Comp.Store.Value, ev);
    }

    private void OnRequestUpdate(EntityUid uid, StoreComponent component, StoreRequestUpdateInterfaceMessage args)
    {
        UpdateUserInterface(args.Actor, GetEntity(args.Entity), component);
    }

    private void BeforeActivatableUiOpen(EntityUid uid, StoreComponent component, BeforeActivatableUIOpenEvent args)
    {
        UpdateUserInterface(args.User, uid, component);
    }

    /// <summary>
    /// Handles whenever a purchase was made.
    /// </summary>
    private void OnBuyRequest(EntityUid uid, StoreComponent component, StoreBuyListingMessage msg)
    {
        if (!TryEnsureListing((uid, component), msg.Listing, out var ensuredListing))
        {
            Log.Debug($"Received a request for a listing with ID {msg.Listing.Id} that wasn't available in {ToPrettyString(uid)}.");
            return;
        }

        var listingInfo = ensuredListing.Value.Data;
        var listing = ensuredListing.Value;
        var buyer = msg.Actor;

        //verify that we can actually buy this listing and it wasn't added
        if (!ListingHasCategory(listing, component.Categories))
            return;

        //condition checking because why not
        if (listingInfo.Conditions != null)
        {
            TryComp<MindComponent>(component.AccountOwner, out var mindComp);

            if (!CheckListing(mindComp?.OwnedEntity ?? buyer, uid, listing.ListingId, listingInfo.Conditions, out _))
                return;
        }

        //check that we have enough money
        var cost = listing.Cost;
        foreach (var (currency, amount) in cost)
        {
            if (!component.Balance.TryGetValue(currency, out var balance) || balance < amount)
            {
                return;
            }
        }

        if (!IsOnStartingMap(uid, component))
            DisableRefund(uid, component);

        //subtract the cash
        foreach (var (currency, amount) in cost)
        {
            component.Balance[currency] -= amount;

            component.BalanceSpent.TryAdd(currency, FixedPoint2.Zero);

            component.BalanceSpent[currency] += amount;

            var ev = new StoreCurrencyChangedEvent();
            ev.Changes.Add(currency, -amount);
            RaiseLocalEvent(uid, ev);
        }

        //spawn entity
        if (listingInfo.ProductEntity != null)
        {
            var product = Spawn(listingInfo.ProductEntity, Transform(buyer).Coordinates);
            _hands.PickupOrDrop(buyer, product);

            HandleRefundComp(uid, component, product);

            var xForm = Transform(product);

            if (xForm.ChildCount > 0)
            {
                var childEnumerator = xForm.ChildEnumerator;
                while (childEnumerator.MoveNext(out var child))
                {
                    component.BoughtEntities.Add(child);
                }
            }
        }

        //give action
        if (!string.IsNullOrWhiteSpace(listingInfo.ProductAction))
        {
            EntityUid? actionId;
            // I guess we just allow duplicate actions?
            // Allow duplicate actions and just have a single list buy for the buy-once ones.
            if (listingInfo.ApplyToMob || !Mind.TryGetMind(buyer, out var mind, out _))
                actionId = _actions.AddAction(buyer, listingInfo.ProductAction);
            else
                actionId = _actionContainer.AddAction(mind, listingInfo.ProductAction);

            // Add the newly bought action entity to the list of bought entities
            // And then add that action entity to the relevant product upgrade listing, if applicable
            if (actionId != null)
            {
                HandleRefundComp(uid, component, actionId.Value);

                if (listingInfo.ProductUpgradeId != null
                    && TryEnsureListing((uid, component), listingInfo.ProductUpgradeId.Value, out var upgradeListing))
                {
                    upgradeListing = upgradeListing.Value with { ProductActionEntity = actionId.Value };
                    component.ModifiedListings[upgradeListing.Value.ListingId] = upgradeListing.Value;
                }
            }
        }

        if (listingInfo is { ProductUpgradeId: not null })
        {
            if (listing.ProductActionEntity != null)
            {
                component.BoughtEntities.Remove(listing.ProductActionEntity.Value);
            }

            if (!_actionUpgrade.TryUpgradeAction(listing.ProductActionEntity, out var upgradeActionId))
            {
                if (listing.ProductActionEntity != null)
                    HandleRefundComp(uid, component, listing.ProductActionEntity.Value);

                return;
            }

            // Make sure any upgrades further in the chain have the correct action entity to upgrade.
            if (listing.Data.ProductUpgradeId != null
                && TryGetListing(listingInfo.ProductUpgradeId.Value, out var listingId)
                && component.ModifiedListings.TryGetValue(listingId.Value, out var upgradeListing)
                && upgradeListing.ProductActionEntity == null)
            {
                upgradeListing.ProductActionEntity = upgradeActionId;
                component.ModifiedListings[listingId.Value] = upgradeListing;
            }

            listing.ProductActionEntity = upgradeActionId;

            if (upgradeActionId != null)
                HandleRefundComp(uid, component, upgradeActionId.Value);
        }

        if (listingInfo.DisableRefund)
        {
            component.RefundAllowed = false;
        }

        if (listingInfo.Effects != null)
        {
            foreach (var entry in listingInfo.Effects)
            {
                var target = entry.Target switch
                {
                    ListingConditionTarget.Buyer => buyer,
                    ListingConditionTarget.Mind => GetBuyerMind(buyer),
                    ListingConditionTarget.Store => uid,
                    _ => throw new ArgumentOutOfRangeException(),
                };

                if (target != null)
                    _effects.TryApplyEffect(target.Value, entry.Effect)
            }
        }

        //log dat shit.
        var logImpact = LogImpact.Low;
        var logExtraInfo = "";
        if (GetExtraLogInfo((uid, component), buyer, out var extraInfo, out var extraLogImpact))
        {
            logImpact = extraLogImpact.Value;
            logExtraInfo = extraInfo;
        }

        _admin.Add(LogType.StorePurchase,
            logImpact,
            $"{ToPrettyString(buyer):player} purchased listing \"{ListingLocalisationHelpers.GetLocalisedNameOrEntityName(listingInfo, ProtoMan)}\" from {ToPrettyString(uid)}{logExtraInfo}.");

        listing.PurchaseAmount++; //track how many times something has been purchased
        if (msg.SoundSource != null && GetEntity(msg.SoundSource) != null)
            _audio.PlayEntity(component.BuySuccessSound, msg.Actor, GetEntity(msg.SoundSource.Value)); //cha-ching!

        var buyFinished = new StoreBuyFinishedEvent(uid, listing);
        RaiseLocalEvent(ref buyFinished);
        component.ModifiedListings[msg.Listing] = buyFinished.PurchasedItem;
        UpdateUserInterface(buyer, uid, component);
    }

    /// <summary>
    /// Handles dispensing the currency you requested to be withdrawn.
    /// </summary>
    /// <remarks>
    /// This would need to be done should a currency with decimal values need to use it.
    /// not quite sure how to handle that
    /// </remarks>
    private void OnRequestWithdraw(EntityUid uid, StoreComponent component, StoreRequestWithdrawMessage msg)
    {
        if (msg.Amount <= 0)
            return;

        //make sure we have enough cash in the bank and we actually support this currency
        if (!component.Balance.TryGetValue(msg.Currency, out var currentAmount) || currentAmount < msg.Amount)
            return;

        //make sure a malicious client didn't send us random shit
        if (!ProtoMan.TryIndex<CurrencyPrototype>(msg.Currency, out var proto))
            return;

        //we need an actually valid entity to spawn. This check has been done earlier, but just in case.
        if (proto.Cash == null || !proto.CanWithdraw)
            return;

        var buyer = msg.Actor;

        FixedPoint2 amountRemaining = msg.Amount;
        var coordinates = Transform(buyer).Coordinates;

        var sortedCashValues = proto.Cash.Keys.OrderByDescending(x => x).ToList();
        foreach (var value in sortedCashValues)
        {
            var cashId = proto.Cash[value];
            var amountToSpawn = (int) MathF.Floor((float) (amountRemaining / value));
            var ents = _stack.SpawnMultipleAtPosition(cashId, amountToSpawn, coordinates);
            if (ents.FirstOrDefault() is {} ent)
                _hands.PickupOrDrop(buyer, ent);
            amountRemaining -= value * amountToSpawn;
        }

        var logImpact = LogImpact.Low;
        var logExtraInfo = "";

        if (component.AccountOwner != null && Mind.TryGetMind(buyer, out var buyerMind, out _) && component.AccountOwner != buyerMind)
        {
            logImpact = LogImpact.Medium;
            logExtraInfo += $" belonging to {ToPrettyString(component.AccountOwner):player}";
        }

        if (GetExtraLogInfo((uid, component), buyer, out var extraInfo, out var extraLogImpact))
        {
            logExtraInfo += extraInfo;
            logImpact = extraLogImpact.Value;
        }

        _admin.Add(LogType.StoreWithdrawal,
            logImpact,
            $"{ToPrettyString(buyer):player} withdrew {msg.Amount} {msg.Currency} from {ToPrettyString(uid)}{logExtraInfo}.");

        component.Balance[msg.Currency] -= msg.Amount;
        UpdateUserInterface(buyer, uid, component);
    }

    private bool GetExtraLogInfo(Entity<StoreComponent> ent,
        EntityUid buyer,
        [NotNullWhen(true)] out string? logExtraInfo,
        [NotNullWhen(true)] out LogImpact? logImpact)
    {
        logExtraInfo = null;
        logImpact = null;
        if (ent.Comp.ExpectedFaction?.Count > 0 && !_npcFaction.IsMemberOfAny(buyer, ent.Comp.ExpectedFaction))
        {
            logImpact = LogImpact.High;
            logExtraInfo = ", but was not from an expected faction";

            _mindShield.GetMindshieldStatus(buyer, out var isMindshielded, out _);
            if (isMindshielded)
            {
                logImpact = LogImpact.Extreme;
                logExtraInfo += " while also possessing a mindshield";
            }

            return true;
        }

        return false;
    }

    private void OnRequestRefund(EntityUid uid, StoreComponent component, StoreRequestRefundMessage args)
    {
        // TODO: Remove guardian/holopara

        if (args.Actor is not { Valid: true } buyer)
            return;

        if (!IsOnStartingMap(uid, component))
        {
            DisableRefund(uid, component);
            UpdateUserInterface(buyer, uid, component);
        }

        if (!component.RefundAllowed || component.BoughtEntities.Count == 0)
            return;

        _admin.Add(LogType.StoreRefund, LogImpact.Low, $"{ToPrettyString(buyer):player} has refunded their purchases from {ToPrettyString(uid):store}");

        for (var i = component.BoughtEntities.Count - 1; i >= 0; i--)
        {
            var purchase = component.BoughtEntities[i];

            if (!Exists(purchase))
                continue;

            component.BoughtEntities.RemoveAt(i);

            _actionContainer.RemoveAction(purchase, logMissing: false);

            Del(purchase);
        }

        component.BoughtEntities.Clear();

        foreach (var (currency, value) in component.BalanceSpent)
        {
            component.Balance[currency] += value;
        }

        // Reset store back to its original state
        RefreshAllListings(component);
        component.BalanceSpent = new();
        UpdateUserInterface(buyer, uid, component);
    }

    private void HandleRefundComp(EntityUid uid, StoreComponent component, EntityUid purchase)
    {
        component.BoughtEntities.Add(purchase);
        var refundComp = EnsureComp<StoreRefundComponent>(purchase);
        refundComp.StoreEntity = uid;
        refundComp.BoughtTime = _timing.CurTime;
    }

    private bool IsOnStartingMap(EntityUid store, StoreComponent component)
    {
        var xform = Transform(store);
        return component.StartingMap == xform.MapUid;
    }

    /// <summary>
    ///     Disables refunds for this store
    /// </summary>
    public void DisableRefund(EntityUid store, StoreComponent? component = null)
    {
        if (!Resolve(store, ref component))
            return;

        component.RefundAllowed = false;
    }
}

/// <summary>
/// Event of successfully finishing purchase in store (<see cref="StoreSystem"/>.
/// </summary>
/// <param name="StoreUid">EntityUid on which store is placed.</param>
/// <param name="PurchasedItem">ListingItem that was purchased.</param>
[ByRefEvent]
public record struct StoreBuyFinishedEvent(
    EntityUid StoreUid,
    StoreListing PurchasedItem
);
