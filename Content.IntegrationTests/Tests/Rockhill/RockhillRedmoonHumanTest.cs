using System.Linq;
using Content.Client.Eye.Blinking;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Body;
using Content.Shared.Eye.Blinking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillRedmoonHumanTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";
    private const string TextureRoot = "/Textures/Rockhill/Mobs/Species/RedmoonHuman";

    private static readonly (HumanoidVisualLayers Layer, string State)[] BodyLayers =
    [
        (HumanoidVisualLayers.Chest, "torso"),
        (HumanoidVisualLayers.Head, "head"),
        (HumanoidVisualLayers.RArm, "r_arm"),
        (HumanoidVisualLayers.LArm, "l_arm"),
        (HumanoidVisualLayers.RHand, "r_hand"),
        (HumanoidVisualLayers.LHand, "l_hand"),
        (HumanoidVisualLayers.RLeg, "r_leg"),
        (HumanoidVisualLayers.LLeg, "l_leg"),
        (HumanoidVisualLayers.RFoot, "r_foot"),
        (HumanoidVisualLayers.LFoot, "l_foot"),
    ];

    [TestCase(Sex.Male, "m")]
    [TestCase(Sex.Female, "f")]
    public async Task HumanUsesAllRedmoonLayersAndCanWearEquipment(Sex sex, string variant)
    {
        await SpawnTarget("MobHuman");
        var human = STarget!.Value;
        await Server.WaitAssertion(() =>
        {
            Server.System<SharedVisualBodySystem>().ApplyProfile(human, new OrganProfileData { Sex = sex });
            var containers = Server.System<SharedContainerSystem>();
            var organs = containers.GetContainer(human, BodyComponent.ContainerID).ContainedEntities;
            var eyes = organs.Single(SEntMan.HasComponent<EyeBlinkingComponent>);
            Assert.That(SEntMan.GetComponent<EyeBlinkingComponent>(eyes).EyelidsSprite,
                Is.EqualTo(new ResPath($"{TextureRoot}/eyelids-{variant}.rsi")));
            Assert.That(Server.System<SharedHandsSystem>().EnumerateHands(human).Count(), Is.EqualTo(2));
            var inventory = Server.System<InventorySystem>();
            var coords = SEntMan.GetComponent<TransformComponent>(human).Coordinates;
            Assert.That(inventory.TryEquip(human, SEntMan.SpawnEntity("ClothingUniformJumpsuitColorGrey", coords),
                "jumpsuit", silent: true), Is.True);
            Assert.That(inventory.TryEquip(human, SEntMan.SpawnEntity("ClothingShoesColorBlack", coords),
                "shoes", silent: true), Is.True);
        });

        await RunTicks(8);
        await Client.WaitAssertion(() =>
        {
            var body = CTarget!.Value;
            var sprites = Client.System<SpriteSystem>();
            var cache = Client.ResolveDependency<IResourceCache>();
            var bodyArt = cache.GetResource<RSIResource>(new ResPath($"{TextureRoot}/parts.rsi")).RSI;

            foreach (var (layer, name) in BodyLayers)
            {
                var state = $"{name}_{variant}";
                Assert.That(sprites.LayerGetRsiState(body, layer, default).Name, Is.EqualTo(state), layer.ToString());
                Assert.That(bodyArt.TryGetState(state, out var frame), Is.True, state);
                Assert.That(frame!.RsiDirections, Is.EqualTo(RsiDirectionType.Dir4), state);
            }
            Assert.That(sprites.LayerGetRsiState(body, HumanoidVisualLayers.Eyes, default).Name, Is.EqualTo($"eyes_{variant}"));
            Assert.That(sprites.LayerMapTryGet(body, $"{ClientEyeBlinkingSystem.LayerPrefix}-0", out _, false), Is.True);
        });
    }

    [Test]
    public async Task DwarfRetainsOriginalBodyArt()
    {
        await SpawnTarget("MobDwarf");
        await Client.WaitAssertion(() =>
        {
            var body = CTarget!.Value;
            var sprites = Client.System<SpriteSystem>();
            Assert.That(sprites.LayerGetRsiState(body, HumanoidVisualLayers.LArm, default).Name, Is.EqualTo("l_arm"));
        });
    }
}
