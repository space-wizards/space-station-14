using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.UnitTesting;
using NUnit.Framework;
using Robust.Client.UserInterface;
using Robust.Shared.IoC;

namespace Content.Tests.Client.UserInterface.Controls;

public sealed class StripeBackTests : RobustUnitTest
{
    public override UnitTestProject Project => UnitTestProject.Client;

    [OneTimeSetUp]
    public void Setup()
    {
        IoCManager.Resolve<IUserInterfaceManager>().InitializeTesting();
    }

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
