using Content.IntegrationTests.Fixtures;

namespace Content.IntegrationTests.Tests;

/// <summary>
/// Just checks errors during startup fail.
/// </summary>
/// <remarks>
/// Really any test could fail this but this is explicit in what it covers (the bare minimum).
/// </remarks>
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
        Assert.That(Pair.Server.IsAlive && Pair.Client.IsAlive);
    }
}
