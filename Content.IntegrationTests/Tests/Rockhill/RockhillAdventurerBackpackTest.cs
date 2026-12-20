using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Client.UserInterface.Systems.Rockhill;
using Content.Shared.Hands.Components;
using Robust.Client.UserInterface.Controls;
using Content.Shared.Hands.EntitySystems;
using Robust.Client.GameObjects;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Content.Shared.Rockhill;
using Robust.Shared.GameObjects;
using Robust.Shared.Containers;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillAdventurerBackpackTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task BackpackOpensStoresItemsAndEquips()
    {
        await SpawnTarget("RockhillAdventurerBackpack");
        var backpack = STarget!.Value;
        await Server.WaitAssertion(() => AssertAppearance(backpack, false));
        await Activate();
        Assert.That(IsUiOpen(StorageComponent.StorageUiKey.Key), Is.True);

        var pen = ToServer(await PlaceInHands("Pen"));
        await Interact();
        await Server.WaitAssertion(() =>
        {
            var containers = Server.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainingContainer((pen, null), out var storage));
            Assert.That(storage!.Owner, Is.EqualTo(backpack));
            Assert.That(Server.System<InventorySystem>().TryEquip(SPlayer, backpack, "back", silent: true));
            AssertAppearance(backpack, true);
        });
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            using var rail = new RockhillRail();
            rail.RefreshBackSlot(CPlayer);
            // XAML namescopes do not include children created dynamically by the rail.
            var view = rail.FindControl<GridContainer>("Equipment").Children
                .SelectMany(cell => cell.Children)
                .OfType<TextureRect>()
                .Single(control => control.Name == "BackItemIcon");
            var bag = CTarget!.Value;
            Assert.That(view.Visible, Is.True);
            Assert.That(view.Texture, Is.SameAs(Client.System<SpriteSystem>().GetIcon(CEntMan.GetComponent<IconComponent>(bag))));
        });
    }

    [Test]
    public async Task PredictedDropUsesSmallSpriteBeforeServerUpdate()
    {
        var netBag = await PlaceInHands("RockhillAdventurerBackpack");
        await RunTicks(5);
        await Client.WaitAssertion(() =>
        {
            var bag = ToClient(netBag);
            var sprites = Client.System<SpriteSystem>();
            Assert.That(sprites.LayerGetRsiState(bag, RockhillBackpackVisuals.Bag, default).Name, Is.EqualTo("icon"));

            // No frame or server ack between TryDrop and checking the visual layer.
            Assert.That(Client.System<SharedHandsSystem>().TryDrop(CPlayer, bag), Is.True);
            Assert.That(Client.System<SharedContainerSystem>().IsEntityInContainer(bag), Is.False);
            Assert.That(sprites.LayerGetRsiState(bag, RockhillBackpackVisuals.Bag, default).Name, Is.EqualTo("ground"));
        });

        await Server.WaitAssertion(() =>
            Assert.That(HandSys.TryDrop(SPlayer, ToServer(netBag)), Is.True));
        await RunTicks(5);
        await Client.WaitAssertion(() =>
            Assert.That(Client.System<SpriteSystem>().LayerGetRsiState(ToClient(netBag),
                RockhillBackpackVisuals.Bag, default).Name, Is.EqualTo("ground")));
    }

    [Test]
    public async Task PredictedPickupUsesStableRightHandIconImmediately()
    {
        await SpawnTarget("RockhillAdventurerBackpack");
        await Client.WaitAssertion(() =>
        {
            var bag = CTarget!.Value;
            var hands = Client.System<SharedHandsSystem>();
            var sprites = Client.System<SpriteSystem>();
            var rightHand = hands.EnumerateHands(CPlayer)
                .Single(id => hands.TryGetHand(CPlayer, id, out var hand) && hand.Value.Location == HandLocation.Right);
            using var rail = new RockhillRail();
            var view = rail.FindControl<LayoutContainer>("Modes").Children
                .Single(control => control.Name == "Hand_r").Children
                .OfType<TextureRect>()
                .Single(control => control.Name == "HandItemIcon_r");
            rail.RefreshHands(CPlayer);
            Assert.That(view.Visible, Is.False);
            Assert.That(sprites.LayerGetRsiState(bag, RockhillBackpackVisuals.Bag, default).Name, Is.EqualTo("ground"));
            Assert.That(hands.TryPickup(CPlayer, bag, rightHand, animate: false), Is.True);

            // Force the stale world art to prove the first HUD update does not sample it.
            // No frame or server response has occurred since pickup.
            sprites.LayerSetRsiState((bag, CEntMan.GetComponent<SpriteComponent>(bag)), RockhillBackpackVisuals.Bag, "ground");
            rail.RefreshHands(CPlayer);
            Assert.That(view.Visible, Is.True);
            Assert.That(view.Texture, Is.SameAs(sprites.GetIcon(CEntMan.GetComponent<IconComponent>(bag))));
            Assert.That(hands.TryDrop(CPlayer, bag), Is.True);
            rail.RefreshHands(CPlayer);
            Assert.That(view.Visible, Is.False);
        });
    }

    private void AssertAppearance(EntityUid backpack, bool expected)
    {
        var appearance = Server.System<SharedAppearanceSystem>();
        Assert.That(appearance.TryGetData<bool>(backpack, RockhillBackpackVisuals.InContainer, out var contained), Is.True);
        Assert.That(contained, Is.EqualTo(expected));
    }
}
