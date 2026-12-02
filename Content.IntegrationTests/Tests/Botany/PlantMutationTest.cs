using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Botany.Traits.Components;
using Content.Shared.EntityConditions;
using Content.Shared.EntityConditions.Conditions.Generic;
using Content.Shared.EntityEffects.Effects.Botany.PlantAttributes;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Toolshed;

namespace Content.IntegrationTests.Tests.Botany;

[TestFixture]
[TestOf(typeof(PlantMutationSystem))]
public sealed class PlantMutationTest : GameTest
{
    private static readonly ProtoId<RandomPlantMutationPrototype> MutationId = "PlantMutationTestPotency";
    private static readonly ProtoId<RandomPlantMutationListPrototype> TableId = "PlantMutationTestTable";
    private const string PlantId = "PlantMutationTestPlant";
    private const string OverriddenPlantId = "PlantMutationTestOverriddenPlant";

    [SidedDependency(Side.Server)] private readonly PlantMutationSystem _mutation = default!;

    public override PoolSettings PoolSettings => new() { Connected = false };

    [TestPrototypes]
    private const string Prototypes = """
        - type: randomPlantMutation
          id: PlantMutationTestPotency
          name: Prototype potency
          effect: !type:PlantAdjustPotency
            amount: 1

        - type: randomPlantMutationList
          id: PlantMutationTestTable
          mutations:
          - baseOdds: 1
            mutation:
              prototype: PlantMutationTestPotency
              name: Table potency
              effect: !type:PlantAdjustPotency
                amount: 2

        - type: entity
          id: PlantMutationTestPlant
          components:
          - type: PlantHolder
          - type: Plant

        - type: entity
          parent: PlantMutationTestPlant
          id: PlantMutationTestOverriddenPlant
          components:
          - type: Plant
            mutationOverrides:
              PlantMutationTestPotency:
                prototype: PlantMutationTestPotency
                name: Plant potency
                effect: !type:PlantAdjustPotency
                  amount: 3
        """;

    [TestCase(false, false, 1f, "Prototype potency")]
    [TestCase(true, false, 2f, "Table potency")]
    [TestCase(true, true, 3f, "Plant potency")]
    [RunOnSide(Side.Server)]
    public void ExplicitMutationUsesOverridePrecedence(bool tableOverride, bool plantOverride, float amount, string name)
    {
        var plant = SpawnPlant(plantOverride);
        var entry = tableOverride
            ? SProtoMan.Index(TableId).Mutations[0].Mutation
            : new RandomPlantMutationOverride { Prototype = MutationId };
        var resolved = PlantMutationSystem.ResolveMutation(entry, plant.Comp, SProtoMan);
        var initialPotency = plant.Comp.Potency;
        Assert.That(resolved.Name, Is.EqualTo(name));
        Assert.That(_mutation.TryAddMutation(plant.AsNullable(), resolved), Is.True);
        Assert.That(_mutation.TryAddMutation(plant.AsNullable(), resolved), Is.True);
        Assert.That(plant.Comp.Potency, Is.EqualTo(initialPotency + 2 * amount));
    }

    [TestCase(false)]
    [TestCase(true)]
    [RunOnSide(Side.Server)]
    public void ExplicitMutationChecksMutationAndEffectConditions(bool effectCondition)
    {
        var plant = SpawnPlant();
        EntityCondition[] conditions =
        [
            new WhitelistCondition { Whitelist = new() { Components = ["PlantTraitSlippery"] } },
        ];
        var effect = new PlantAdjustPotency();
        if (effectCondition)
            effect.Conditions = conditions;

        var resolved = new ResolvedPlantMutation("Conditional potency", null, effect, effectCondition ? null : conditions);
        var initialPotency = plant.Comp.Potency;
        Assert.That(_mutation.TryAddMutation(plant.AsNullable(), resolved), Is.False);
        Assert.That(plant.Comp.Potency, Is.EqualTo(initialPotency));

        SEntMan.AddComponent<PlantTraitSlipperyComponent>(plant);
        Assert.That(_mutation.TryAddMutation(plant.AsNullable(), resolved), Is.True);
        Assert.That(plant.Comp.Potency, Is.EqualTo(initialPotency + 1));
    }

    [Test, RunOnSide(Side.Server)]
    public void RandomMutationsRetainMultipleTriggers()
    {
        var plant = SpawnPlant();
        var initialPotency = plant.Comp.Potency;
        _mutation.CheckRandomMutations(plant.AsNullable(), TableId, 3f);
        Assert.That(plant.Comp.Potency, Is.EqualTo(initialPotency + 6));
    }

    [TestCase("RandomPlantMutations", "slippery")]
    [TestCase("PlantMutationTestTable", "table potency")]
    [RunOnSide(Side.Server)]
    public void MutationCommandUsesPrototypeAndTableNames(string table, string name)
    {
        var plant = SpawnPlant(plantOverride: true);
        var initialPotency = plant.Comp.Potency;
        var toolshed = Server.ResolveDependency<ToolshedManager>();
        var shell = Server.ResolveDependency<IConsoleHost>().LocalShell;
        Assert.That(toolshed.InvokeCommand(shell, $"plant:addmutation {table} \"{name}\"", new[] { plant },
            out var result, out var context), Is.True);
        Assert.That(result, Is.InstanceOf<IEnumerable<Entity<PlantComponent>>>());
        var plants = ((IEnumerable<Entity<PlantComponent>>) result).ToArray();
        Assert.That(context.HasErrors, Is.False);
        Assert.That(plants, Is.EqualTo(new[] { plant }));
        if (table == "RandomPlantMutations")
            Assert.That(SEntMan.HasComponent<PlantTraitSlipperyComponent>(plant), Is.True);
        else
            Assert.That(plant.Comp.Potency, Is.EqualTo(initialPotency + 3));
    }

    private Entity<PlantComponent> SpawnPlant(bool plantOverride = false)
    {
        var uid = SSpawn(plantOverride ? OverriddenPlantId : PlantId);
        return (uid, SComp<PlantComponent>(uid));
    }
}
