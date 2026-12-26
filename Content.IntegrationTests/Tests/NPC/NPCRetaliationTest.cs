using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.NPC;

/// <summary>
/// Tests that NPCs retaliate against their attacker even when holding a harmless item,
/// and that they don't drop weapons they are already fighting with.
/// </summary>
[TestFixture]
public sealed class NPCRetaliationTest : GameTest
{
    private static readonly EntProtoId MonkeyProtoId = "MobMonkey";
    private static readonly EntProtoId BananaProtoId = "FoodBanana";
    private static readonly EntProtoId AttackerProtoId = "MobHuman";
    private const string HostileHumanoidProtoId = "NPCRetaliationTestHostileHumanoid";

    /// <summary>
    /// Evil humanoid with no loadout so the test controls its gear.
    /// </summary>
    [TestPrototypes]
    private static readonly string HostileHumanoidPrototypes = $"""
        - type: entity
          parent: MobHuman
          id: {HostileHumanoidProtoId}
          components:
          - type: NpcFactionMember
            factions:
            - Syndicate
          - type: HTN
            rootTask:
              task: SimpleHumanoidHostileCompound
        """;

    [SidedDependency(Side.Server)] private DamageableSystem _sDamageable = default!;
    [SidedDependency(Side.Server)] private SharedHandsSystem _sHands = default!;

    [Test]
    [Description("Checks that an aggravated NPC holding a harmless item drops it so it can fight back.")]
    public async Task AggroNpcHoldingHarmlessItemDropsIt()
    {
        EntityUid monkey = default;
        EntityUid banana = default;
        EntityUid attacker = default;

        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coordinates = TestMap!.GridCoords;

            monkey = SSpawnAtPosition(MonkeyProtoId, coordinates);
            attacker = SSpawnAtPosition(AttackerProtoId, new EntityCoordinates(TestMap!.Grid, 1f, 0f));
            banana = SSpawnAtPosition(BananaProtoId, coordinates);

            Assert.That(_sHands.TryPickup(monkey, banana), "Could not place the banana in the monkey's hand.");
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_sHands.IsHolding(monkey, banana),
                Is.True,
                "The monkey stopped holding the banana before being attacked.");

            var damage = new DamageSpecifier
            {
                DamageDict =
                {
                    ["Blunt"] = 5,
                },
            };
            Assert.That(_sDamageable.TryChangeDamage(monkey, damage, origin: attacker), "Could not damage the monkey.");
        });

        await RunTicksSync(60);

        await Server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SEntMan.EntityExists(banana), "The banana was deleted instead of dropped.");
                Assert.That(_sHands.IsHolding(monkey, banana),
                    Is.False,
                    "The monkey is still holding the harmless item and cannot fight back.");
            }
        });
    }

    [Test]
    [Description(
        "Checks that an aggravated NPC already holding a melee weapon keeps holding it without unexpected behavior like a drop-grab loop.")]
    public async Task AggroNpcWithWeaponDoesNotDropLoop()
    {
        EntityUid hostileHumanoid = default;
        EntityUid crowbar = default;
        EntityUid attacker = default;

        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coordinates = TestMap!.GridCoords;

            hostileHumanoid = SSpawnAtPosition(HostileHumanoidProtoId, coordinates);
            attacker = SSpawnAtPosition(AttackerProtoId, new EntityCoordinates(TestMap!.Grid, 1f, 0f));
            crowbar = SSpawnAtPosition("Crowbar", coordinates);

            Assert.That(_sHands.TryPickup(hostileHumanoid, crowbar),
                "Could not place the crowbar in the humanoid's hand.");
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_sHands.IsHolding(hostileHumanoid, crowbar),
                Is.True,
                "The humanoid stopped holding the crowbar before being attacked.");

            var damage = new DamageSpecifier
            {
                DamageDict =
                {
                    ["Blunt"] = 5,
                },
            };
            Assert.That(_sDamageable.TryChangeDamage(hostileHumanoid, damage, origin: attacker),
                "Could not damage the humanoid.");
        });

        for (var i = 0; i < 40; i++)
        {
            await RunTicksSync(1);

            await Server.WaitAssertion(() =>
            {
                Assert.That(_sHands.IsHolding(hostileHumanoid, crowbar),
                    Is.True,
                    "The humanoid dropped its melee weapon while aggravated (drop/pickup loop).");
            });
        }
    }

    [Test]
    [Description(
        "Checks that an aggravated NPC holding a melee item with no melee damage drops it instead of attacking with it.")]
    public async Task AggroNpcHoldingZeroDamageMeleeItemDropsIt()
    {
        EntityUid monkey = default;
        EntityUid can = default;
        EntityUid attacker = default;

        await CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var coordinates = TestMap!.GridCoords;

            monkey = SSpawnAtPosition(MonkeyProtoId, coordinates);
            attacker = SSpawnAtPosition(AttackerProtoId, new EntityCoordinates(TestMap!.Grid, 1f, 0f));
            can = SSpawnAtPosition("DrinkColaCan", coordinates);

            Assert.That(_sHands.TryPickup(monkey, can), "Could not place the cola can in the monkey's hand.");
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_sHands.IsHolding(monkey, can),
                Is.True,
                "The monkey stopped holding the can before being attacked.");

            var damage = new DamageSpecifier
            {
                DamageDict =
                {
                    ["Blunt"] = 5,
                },
            };
            Assert.That(_sDamageable.TryChangeDamage(monkey, damage, origin: attacker), "Could not damage the monkey.");
        });

        await RunTicksSync(60);

        await Server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SEntMan.EntityExists(can), "The can was deleted instead of dropped.");
                Assert.That(_sHands.IsHolding(monkey, can),
                    Is.False,
                    "The monkey is still holding the zero-damage item and attacking with it for no damage.");
            }
        });
    }
}
