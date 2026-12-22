#nullable enable
using System.Text;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Cargo.Systems;
using Content.Shared.Research.Prototypes;

namespace Content.IntegrationTests.Tests.Lathe;

[TestFixture]
public sealed class LatheRecipeCostTest : GameTest
{
    [SidedDependency(Side.Server)] private PricingSystem _price = default!;

    // TODO: Currently this doesn't account for material discounted lathes. Need to consider lowering the tolerance
    // This controls the limit of how much price arbitrage can be tolerated to not cause a test fail.
    // Any lower than 10 is usually not worth enough to even print at all.
    private const double Tolerance = 10;

    [Test]
    [Description("Checks that all lathe recipes don't produce items that are worth more than the materials they're made out of.")]
    public async Task LatheRecipesNoArbitrageTest()
    {
        StringBuilder? fails = null;
        await Pair.Server.WaitAssertion(() =>
        {
            var recipes = Pair.Server.ProtoMan.EnumeratePrototypes<LatheRecipePrototype>();
            foreach (var recipe in recipes)
            {
                if (recipe.IgnoreArbitrage)
                    continue;
                
                var resultPrice = Math.Round(_price.GetLatheRecipePrice(recipe));
                var matPrice = 0.0;
                bool ignoreRecipe = false;
                foreach (var (materialId, count) in recipe.Materials)
                {
                    var material = Pair.Server.ProtoMan.Index(materialId);

                    if (material.IgnoreArbitrage)
                        ignoreRecipe = true;

                    matPrice += material.Price * count;
                }

                if (ignoreRecipe)
                    continue;

                matPrice = Math.Round(matPrice);

                if (resultPrice > matPrice + Tolerance)
                {
                    fails ??= new StringBuilder();
                    fails.AppendLine($"ID: {recipe.ID} Materials: {matPrice} Result: {resultPrice} Dif: {resultPrice - matPrice}");
                }
            }
        });

        if (fails != null)
        {
            fails.AppendLine("Following RecipePrototypes are giving Arbitrage when printed!");
            Assert.Fail(fails.ToString());
        }
    }
}
