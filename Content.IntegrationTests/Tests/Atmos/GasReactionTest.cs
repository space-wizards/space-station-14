using System.Diagnostics;
using System.IO;

using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Atmos;

namespace Content.IntegrationTests.Tests.Atmos;

[SingleThreaded] // need separate output per file
[NonParallelizable]
[TestFixture]
public sealed class GasReactionTest : GameTest
{
    [SidedDependency(Side.Server)] protected Server.Atmos.EntitySystems.AtmosphereSystem SAtmos = default!;
    private TextWriterTraceListener _traceListener;
    private string _logFilePath;

    /**
     * Capture one trace per test into a file for plotting reaction results.
     */
    [SetUp]
    public void Setup()
    {
        _logFilePath = $"{TestContext.CurrentContext.Test.Name}.log";
        File.Delete(_logFilePath); // for local runs, delete trace from previous runs, if exists
        _traceListener = new TextWriterTraceListener(_logFilePath);
        Trace.Listeners.Add(_traceListener);
        Trace.AutoFlush = true;
    }

    [TearDown]
    public void TearDown()
    {
        if (_traceListener != null)
        {
            Trace.Listeners.Remove(_traceListener);
            _traceListener.Flush();
            _traceListener.Dispose();
            _traceListener = null;
        }

        TestContext.AddTestAttachment(_logFilePath, "Reaction Log");
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase(Atmospherics.FireMinimumTemperatureToExist + 100f)]
    public void TestReactPlasmaFire(float T)
    {
        var mix = new GasMixture(Atmospherics.CellVolume){Temperature = T};
        mix.AdjustMoles(Gas.Plasma, 10f);
        mix.AdjustMoles(Gas.Oxygen, 90f);
        runReactions(mix);
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase(Atmospherics.FireMinimumTemperatureToExist + 100f)]
    public void TestReactTritiumFire(float T)
    {
        var mix = new GasMixture(Atmospherics.CellVolume){Temperature = T};
        mix.AdjustMoles(Gas.Tritium, 20f);
        mix.AdjustMoles(Gas.Oxygen, 100f);
        runReactions(mix);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void TestReactFrezon()
    {
        GasMixture mix = newStdMix();
        mix.AdjustMoles(Gas.Frezon, 1f);
        runReactions(mix);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void TestReactMakeFrezon()
    {
        var mix = new GasMixture(Atmospherics.CellVolume)
        {
            Temperature = Atmospherics.FrezonProductionMaxEfficiencyTemperature
        };
        mix.AdjustMoles(Gas.Nitrogen, 10f);
        mix.AdjustMoles(Gas.Tritium, 5f);
        mix.AdjustMoles(Gas.Oxygen, 100f);
        runReactions(mix);
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase(450)]
    [TestCase(650)]
    public void TestReactAmmonia(float T)
    {
        var mix = new GasMixture(Atmospherics.CellVolume){Temperature = T};
        mix.AdjustMoles(Gas.Ammonia, 100f);
        mix.AdjustMoles(Gas.Oxygen, 100f);
        runReactions(mix);
    }

    [Test]
    [RunOnSide(Side.Server)]
    [TestCase(2000)]
    [TestCase(10000)]
    public void TestReactSuperHotMess(float T)
    {
        var mix = new GasMixture(Atmospherics.CellVolume){Temperature = T};
        mix.AdjustMoles(Gas.Oxygen, 100f);
        mix.AdjustMoles(Gas.Nitrogen, 100f);
        mix.AdjustMoles(Gas.CarbonDioxide, 100f);
        mix.AdjustMoles(Gas.Plasma, 100f);
        mix.AdjustMoles(Gas.Tritium, 100f);
        mix.AdjustMoles(Gas.WaterVapor, 100f);
        mix.AdjustMoles(Gas.Ammonia, 100f);
        mix.AdjustMoles(Gas.NitrousOxide, 100f);
        mix.AdjustMoles(Gas.Frezon, 100f);
        runReactions(mix);
    }

    private void runReactions(GasMixture mix)
    {
        GasMixture last;
        for (int i = 0; i < 100; i++) {
            Trace.WriteLine($"Step: {i}, {mix.ToPrettyString()}");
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
