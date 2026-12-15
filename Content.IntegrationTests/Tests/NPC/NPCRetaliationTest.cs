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
/// Tests that NPCs retaliate against their attacker even when holding a harmless item.
/// </summary>
[TestFixture]
public sealed class NPCRetaliationTest : GameTest
{
    private static readonly EntProtoId MonkeyProtoId = "MobMonkey";
    private static readonly EntProtoId BananaProtoId = "FoodBanana";
    private static readonly EntProtoId AttackerProtoId = "MobHuman";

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
}
