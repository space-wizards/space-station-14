#nullable enable
using Content.IntegrationTests.Fixtures;

namespace Content.IntegrationTests.Tests;

/// <summary>
/// Just checks errors during startup fail.
/// </summary>
/// Really any test could fail this but this is explicit in what it covers (the bare minimum).
public sealed class StartupErrorsTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Fresh = true,
        Connected = true,
    };

    [Test]
    public void TestNoStartupErrors()
    {
        // Error logs get checked when the pair is returned after the test.
        Assert.That(Pair.Server.IsAlive && Pair.Client.IsAlive);
    }
}
