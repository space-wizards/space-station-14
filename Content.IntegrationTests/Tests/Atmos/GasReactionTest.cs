using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Atmos;

namespace Content.IntegrationTests.Tests.Atmos;

[TestFixture]
public sealed class GasReactionTest : AtmosTest
{
    [Test]
    public async Task TestReactTritiumFire()
    {
        var mix = new GasMixture(Atmospherics.CellVolume)
        {
            Temperature = Atmospherics.FireMinimumTemperatureToExist + 100f
        };
        mix.AdjustMoles(Gas.Tritium, 20f);
        mix.AdjustMoles(Gas.Oxygen, 100f);
        runReactions(mix);
    }

    [Test]
    public async Task TestReactFrezon()
    {
        GasMixture mix = newStdMix();
        mix.AdjustMoles(Gas.Frezon, 1f);
        runReactions(mix);
    }

    [Test]
    public async Task TestReactAmmonia()
    {
        var mix = new GasMixture(Atmospherics.CellVolume)
        {
            Temperature = 450
        };
        mix.AdjustMoles(Gas.Ammonia, 100f);
        mix.AdjustMoles(Gas.Oxygen, 100f);
        runReactions(mix);
    }

    private void runReactions(GasMixture mix)
    {
        GasMixture last;
        for (int i = 0; i < 100; i++) {
            TestContext.Out.WriteLine($"Step: {i}, {mix.ToPrettyString()}");
            last = mix.Clone();
            SAtmos.React(mix, null);

            // If no change, break out early
            if (last.Equals(mix))
                break;
        }
    }

    private GasMixture newStdMix()
    {
        var mix = new GasMixture(Atmospherics.CellVolume)
        {
            Temperature = Atmospherics.T20C
        };
        mix.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
        mix.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
        return mix;
    }
}
