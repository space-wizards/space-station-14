#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.PDA.Ringer;
using Content.Server.Traitor.Uplink;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.StoreDiscount.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests;

public sealed class StoreTests : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedStoreSystem _store = default!;
    [SidedDependency(Side.Server)] private readonly UplinkSystem _uplink = default!;
    [SidedDependency(Side.Server)] private readonly RingerSystem _ringer = default!;
    [SidedDependency(Side.Server)] private readonly InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private readonly SharedMindSystem _mind = default!;

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  name: InventoryPdaDummy
  id: InventoryPdaDummy
  parent: BasePDA
  components:
  - type: Clothing
    QuickEquip: false
    slots:
    - idcard
  - type: Pda
";

    [Test]
    [Description("Tests that a traitor PDA works as a store, that it can purchase, discount and refund items.")]
    public async Task StoreDiscountAndRefund()
    {
        await CreateTestMap();

        var serverRandom = Server.ResolveDependency<IRobustRandom>();
        serverRandom.SetSeed(534);

        EntityUid human;
        EntityUid uniform;
        EntityUid pda;

        var listingPrototypes = SProtoMan.EnumeratePrototypes<ListingPrototype>().ToArray();
        var coordinates = TestMap.GridCoords;

        await Server.WaitAssertion(() =>
        {
            human = SSpawnAtPosition("MobHuman", coordinates);
            uniform = SSpawnAtPosition("UniformDummy", coordinates);
            pda = SSpawnAtPosition("InventoryPdaDummy", coordinates);

            Assume.That(_inventory.TryEquip(human, uniform, "jumpsuit"));
            Assume.That(_inventory.TryEquip(human, pda, "id"));

            var mind = _mind.CreateMind(null);
            _mind.TransferTo(mind, human, mind: mind);

            FixedPoint2 originalBalance = 20;
            _uplink.AddUplink(human, originalBalance, out var notes, pda, true);

            Assert.That(notes, Is.Not.Null);
            _ringer.TryMatchRingtoneToStore(notes!, out var storeEnt);
            Assert.That(storeEnt.HasValue);
            var storeComponent = SEntMan.GetComponent<StoreComponent>(storeEnt.Value);
            var discountComponent = SEntMan.GetComponent<StoreDiscountComponent>(storeEnt.Value);
            Assert.That(
                discountComponent.Discounts,
                Has.Exactly(6).Items,
                $"After applying discount total discounted items count was expected to be '6' "
                + $"but was actually {discountComponent.Discounts.Count} - this can be due to discount "
                + $"categories settings (maxItems, weight) not being realistically set, or default "
                + $"discounted count being changed from '6' in StoreDiscountSystem.InitializeDiscounts."
            );
            var discountedListingItems = storeComponent.ModifiedListings.Values
                                                       .Where(x => x.IsCostModified)
                                                       .OrderBy(x => x.ListingId.Id)
                                                       .ToArray();
            Assert.That(discountComponent.Discounts
                                         .Select(x => x.ListingId),
                Is.EquivalentTo(discountedListingItems.Select(x => x.ListingId)),
                $"{nameof(StoreComponent)}.{nameof(StoreComponent.ModifiedListings)} does not contain all "
                + $"items that are marked as discounted, or they don't have flag '{nameof(StoreListing.IsCostModified)}'"
                + $"flag as 'true'. This marks the fact that cost modifier of discount is not applied properly!"
            );

            // The storeComponent returns discounted items with conditions randomly, so we remove these to sanitize the data.
            for (int i = 0; i < discountedListingItems.Length; i++)
            {
                discountedListingItems[i].Data.Conditions = null;
            }

            // Refund action requests re-generation of listing items so we will be re-acquiring items from component a lot of times.
            var itemIds = discountedListingItems.Select(x => x.ListingId);
            foreach (var itemId in itemIds)
            {
                using (Assert.EnterMultipleScope())
                {
                    storeComponent.RefundAllowed = true;

                    var discountedListingItem = storeComponent.ModifiedListings[itemId];
                    var plainDiscountedCost = discountedListingItem.Cost[UplinkSystem.TelecrystalCurrencyPrototype];

                    var prototype = listingPrototypes.First(x => x.ListingId == discountedListingItem.ListingId);

                    var prototypeCost = prototype.Data.Cost[UplinkSystem.TelecrystalCurrencyPrototype];
                    var discountDownTo = prototype.Data.DiscountDownTo[UplinkSystem.TelecrystalCurrencyPrototype];
                    Assert.That(plainDiscountedCost.Value, Is.GreaterThanOrEqualTo(discountDownTo.Value), "Expected discounted cost to be greater then DiscountDownTo value.");
                    Assert.That(plainDiscountedCost.Value, Is.LessThan(prototypeCost.Value), "Expected discounted cost to be lower then prototype cost.");

                    var buyMsg = new StoreBuyListingMessage(discountedListingItem.ListingId, null) { Actor = human };
                    SEntMan.EventBus.RaiseLocalEvent(storeEnt.Value, buyMsg);

                    // Reassign because the value type was changed
                    discountedListingItem = storeComponent.ModifiedListings[itemId];

                    var newBalance = storeComponent.Balance[UplinkSystem.TelecrystalCurrencyPrototype];
                    Assert.That(newBalance.Value, Is.EqualTo((originalBalance - plainDiscountedCost).Value), "Expected to have balance reduced by discounted cost");
                    Assert.That(
                        discountedListingItem.IsCostModified,
                        Is.False,
                        $"Expected item cost to not be modified after Buying discounted item."
                    );
                    var costAfterBuy = discountedListingItem.Cost[UplinkSystem.TelecrystalCurrencyPrototype];
                    Assert.That(costAfterBuy.Value, Is.EqualTo(prototypeCost.Value), "Expected cost after discount refund to be equal to prototype cost.");

                    var refundMsg = new StoreRequestRefundMessage { Actor = human };
                    SEntMan.EventBus.RaiseLocalEvent(storeEnt.Value, refundMsg);

                    // get refreshed item after refund re-generated items
                    discountedListingItem = storeComponent.ModifiedListings[itemId];

                    // The storeComponent can give a discounted item a condition at random, so we remove it to sanitize the data.
                    discountedListingItem.Data.Conditions = null;

                    var afterRefundBalance = storeComponent.Balance[UplinkSystem.TelecrystalCurrencyPrototype];
                    Assert.That(afterRefundBalance.Value, Is.EqualTo(originalBalance.Value), "Expected refund to return all discounted cost value.");
                    Assert.That(
                        discountComponent.Discounts.First(x => x.ListingId == discountedListingItem.ListingId).Count,
                        Is.Zero,
                        "Discounted count should still be zero even after refund."
                    );

                    Assert.That(
                        discountedListingItem.IsCostModified,
                        Is.False,
                        $"Expected item cost to not be modified after Buying discounted item (even after refund was done)."
                    );
                    var costAfterRefund = discountedListingItem.Cost[UplinkSystem.TelecrystalCurrencyPrototype];
                    Assert.That(costAfterRefund.Value, Is.EqualTo(prototypeCost.Value), "Expected cost after discount refund to be equal to prototype cost.");
                }
            }

        });
    }
}
