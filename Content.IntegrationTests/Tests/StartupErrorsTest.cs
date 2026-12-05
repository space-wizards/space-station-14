using Content.IntegrationTests.Fixtures;

namespace Content.IntegrationTests;

/// <summary>
/// Just checks errors during startup fail.
/// </summary>
/// <remarks>
/// Really any test could fail this but this is explicit in what it covers (the bare minimum).
/// </remarks>
[Order(0)]
public sealed class StartupErrorsTest : GameTest
{
    public static bool IsMinimalStartupSmokeFailed = false;

    public override PoolSettings PoolSettings => new()
    {
        Fresh = true,
        Connected = true,
    };

    [Test]
    public void TestNoStartupErrors()
    {
        var noErrors = Pair.Server.IsAlive && Pair.Client.IsAlive;

        IsMinimalStartupSmokeFailed = !noErrors;

        Assert.That(noErrors);
    }
}
