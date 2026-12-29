using System.Numerics;
using Content.Client.UserInterface.Controls;
using NUnit.Framework;
using Robust.Client.UserInterface;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.UnitTesting;

namespace Content.Tests.Client.UserInterface.Controls;
/// <summary>
/// Regression tests for <see cref="StripeBack"/>.
/// </summary>
/// <remarks>
/// When the available height is smaller than the control's required padding,
/// StripeBack must prevent inverted layout bounds, which can trigger
/// assertions during rendering in Debug builds.
/// </remarks>
[TestFixture]
public sealed class StripeBackTests : RobustUnitTest
{
    /// <summary>
    /// Runs the StripeBack layout tests using the client test environment.
    /// </summary>
    public override UnitTestProject Project => UnitTestProject.Client;

    /// <summary>
    /// Initializes the UI manager for testing so that StripeBack controls
    /// can be measured and arranged without the full game UI setup.
    /// </summary>
    [OneTimeSetUp]
    public void Setup()
    {
        IoCManager.Resolve<IUserInterfaceManager>().InitializeTesting();
    }

    /// <summary>
    /// Verifies that StripeBack does not produce inverted child bounds when
    /// the available height is insufficient for its configured edges and margins.
    /// </summary>
    /// <param name="height"> The height available for arranging the control. </param>
    /// <param name="topEdge"> Whether the top edge is enabled. </param>
    /// <param name="bottomEdge"> Whether the bottom edge is enabled. </param>
    /// <param name="margins"> Whether the control's margins are enabled. </param>
    /// <param name="expectedContentHeight">
    /// The expected height of the child after arrangement, clamped to zero when
    /// the available space is insufficient.
    /// </param>
    [TestCase(20f, true, true, true, 8f)]
    [TestCase(12f, true, true, true, 0f)]
    [TestCase(11.999998f, true, true, true, 0f)]
    [TestCase(8f, true, true, true, 0f)]
    [TestCase(3f, true, true, true, 0f)]
    [TestCase(0f, true, true, true, 0f)]
    [TestCase(5f, true, false, true, 0f)]
    [TestCase(5f, false, true, true, 0f)]
    [TestCase(3f, true, true, false, 0f)]
    [TestCase(20f, false, false, false, 20f)]
    public void TestArrangeDoesNotInvertBounds(
        float height,
        bool topEdge,
        bool bottomEdge,
        bool margins,
        float expectedContentHeight)
    {
        var stripe = new StripeBack
        {
            HasTopEdge = topEdge,
            HasBottomEdge = bottomEdge,
            HasMargins = margins,
        };

        var child = new Control();
        stripe.AddChild(child);

        var rect = new UIBox2(Vector2.Zero, new Vector2(61.09722f, height));

        Assert.DoesNotThrow(() => stripe.Arrange(rect));

        Assert.That(child.Height, Is.EqualTo(expectedContentHeight).Within(0.00001f));
    }

}
