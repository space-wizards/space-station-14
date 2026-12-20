using Content.Client.UserInterface.Systems.Rockhill;
using Content.Client.Viewport;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Client.UserInterface.Controls;
using System.Numerics;
using System.Linq;
using Robust.Client.ResourceManagement;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillRailTest : GameTest
{
    [Test]
    [RunOnSide(Side.Client)]
    public void RailLoadsNativeControls()
    {
        using var rail = new RockhillRail();
        rail.FindControl<BoxContainer>("RailContents").Visible = true;
        rail.ConfigureViewport(new Vector2(800, 516), 1400f);
        rail.Measure(new Vector2(800, 516));

        var frame = rail.FindControl<TextureRect>("OriginalFrame");
        Assert.That(frame.Texture, Is.Not.Null);
        Assert.That(frame.Texture!.Width, Is.EqualTo(160));
        Assert.That(frame.Texture.Height, Is.EqualTo(480));
        Assert.That(rail.FindControl<TextureRect>("BodyIcon").Texture?.Width, Is.EqualTo(64));
        Assert.That(rail.FindControl<LayoutContainer>("BodyZones").Children.Count(), Is.EqualTo(12));
        Assert.That(rail.FindControl<Button>("InventoryFallback").Visible, Is.True);
        Assert.That(rail.DesiredSize.X, Is.GreaterThanOrEqualTo(160f));
        Assert.That(rail.DesiredSize.Y, Is.GreaterThanOrEqualTo(480f));

        rail.ConfigureViewport(new Vector2(1920, 1080));
        rail.Measure(new Vector2(1920, 1080));
        Assert.That(frame.DesiredSize.Y, Is.EqualTo((1920f * 0.16f - 6f) * 3f).Within(2f));
        Assert.That(frame.DesiredSize.Y / frame.DesiredSize.X, Is.EqualTo(3f).Within(0.02f));

        rail.ConfigureViewport(new Vector2(640, 350), 1000f);
        rail.Measure(new Vector2(640, 350));
        Assert.That(frame.DesiredSize.Y, Is.EqualTo(314f).Within(2f));
        Assert.That(frame.DesiredSize.Y / frame.DesiredSize.X, Is.EqualTo(3f).Within(0.02f));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void DockReservesWorldSpaceAndRestoresItWhenCollapsed()
    {
        using var host = new LayoutContainer();
        var world = new LayoutContainer();
        host.AddChild(world);
        LayoutContainer.SetAnchorPreset(world, LayoutContainer.LayoutPreset.Wide);
        var rail = new RockhillRail();
        var view = new ScalingViewport { ViewportSize = new Vector2i(672, 480) };
        world.AddChild(view);
        LayoutContainer.SetAnchorPreset(view, LayoutContainer.LayoutPreset.Wide);
        rail.DockTo(host, world, view);
        var frame = world.Children.OfType<RockhillViewportFrame>().Single();
        var backing = host.Children.OfType<RockhillDockBacking>().Single();

        var screen = new Vector2(1280, 720);
        rail.ConfigureViewport(screen);
        rail.SetDockVisible(true);
        host.Measure(screen);
        host.Arrange(UIBox2.FromDimensions(Vector2.Zero, screen));

        Assert.That(world.Position.X, Is.EqualTo(205).Within(1f));
        Assert.That(view.PresentationZoom, Is.EqualTo(1.2f));
        Assert.That(frame.Visible, Is.True);
        Assert.That(backing.Visible, Is.True);
        Assert.That(backing.Size.X, Is.EqualTo(world.Position.X).Within(1f));
        Assert.That(backing.Size.Y, Is.EqualTo(screen.Y).Within(1f));
        Assert.That(backing.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
        Assert.That(frame.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
        Assert.That(frame.DesiredSize, Is.EqualTo(Vector2.Zero));
        Assert.That(world.Position.X + world.Width, Is.EqualTo(screen.X).Within(1f));
        Assert.That(world.Height, Is.EqualTo(screen.Y).Within(1f));

        rail.SetDockVisible(false);
        host.Measure(screen);
        host.Arrange(UIBox2.FromDimensions(Vector2.Zero, screen));
        Assert.That(world.Position.X, Is.EqualTo(0));
        Assert.That(view.PresentationZoom, Is.EqualTo(1f));
        Assert.That(frame.Visible, Is.False);
        Assert.That(backing.Visible, Is.False);
        Assert.That(world.Width, Is.EqualTo(screen.X).Within(1f));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void TexturedVitalsUseClampedLiveValuesAndOriginalArt()
    {
        using var rail = new RockhillRail();
        var gauge = rail.FindControl<TextureRect>("GaugeBase").Texture;
        Assert.That(gauge, Is.Not.Null);
        Assert.That(gauge!.Width, Is.EqualTo(26));
        Assert.That(gauge.Height, Is.EqualTo(64));
        Assert.That(RockhillRail.GaugeLevel(15, 100), Is.EqualTo(15));
        Assert.That(RockhillRail.GaugeLevel(500, 100), Is.EqualTo(100));
        Assert.That(RockhillRail.GaugeLevel(50, 0), Is.Zero);
        Assert.That(RockhillRail.HeartFrameForBlood(100, false), Is.EqualTo("redmoon-dam0"));
        Assert.That(RockhillRail.HeartFrameForBlood(58, false), Is.EqualTo("redmoon-dam40"));
        Assert.That(RockhillRail.HeartFrameForBlood(100, true), Is.EqualTo("redmoon-damelse"));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void RailUsesRegisteredSourceCoordinatesAndSeparateBiteArt()
    {
        using var rail = new RockhillRail();
        rail.ConfigureViewport(new Vector2(800, 516), 1400f);
        var modes = rail.FindControl<LayoutContainer>("Modes");
        var bite = modes.Children.Single(control => control.Name == "Mode_bite");
        var mood = modes.Children.Single(control => control.Name == "Mode_mood");
        var feint = modes.Children.Single(control => control.Name == "Mode_feint");
        var combat = modes.Children.Single(control => control.Name == "Mode_combat");
        var bottom = rail.FindControl<BoxContainer>("EquipmentBottom");
        var equipment = rail.FindControl<GridContainer>("Equipment");
        var heart = rail.FindControl<TextureRect>("HeartIcon");
        var frame = rail.FindControl<TextureRect>("GaugeBase");

        AssertPosition(bite, 16, 224);
        AssertPosition(mood, 64, 128);
        AssertPosition(feint, 16, 192);
        AssertPosition(combat, 112, 192);
        AssertPosition(equipment, 32, 256);
        AssertPosition(bottom, 48, 416);
        AssertPosition(heart, 134, 84);
        AssertPosition(frame, 128, 128);
        Assert.That(((TextureRect) bite.Children.Single(control => control is TextureRect)).Texture?.Height,
            Is.EqualTo(8));
        Assert.That(equipment.Children.Count(), Is.EqualTo(15));
        Assert.That(bottom.Children.Count(), Is.EqualTo(2));
    }

    [Test]
    [RunOnSide(Side.Client)]
    public void MoodUsesOriginalFrameBehindFaceAndScalesTogether()
    {
        using var rail = new RockhillRail();
        var modes = rail.FindControl<LayoutContainer>("Modes");
        var mood = (ContainerButton) modes.Children.Single(control => control.Name == "Mode_mood");
        var layers = mood.Children.OfType<TextureRect>().ToArray();
        var cache = IoCManager.Resolve<IResourceCache>();
        Assert.That(layers, Has.Length.EqualTo(2));
        Assert.That(layers[0].Texture,
            Is.SameAs(cache.GetResource<TextureResource>("/Textures/Rockhill/Hud/redmoon/face-stressback.png").Texture));
        Assert.That(layers[1].Texture,
            Is.SameAs(cache.GetResource<TextureResource>("/Textures/Rockhill/Hud/redmoon/face-stress1.png").Texture));
        Assert.That(mood.MouseFilter, Is.Not.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
        foreach (var layer in layers)
            Assert.That(layer.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));

        foreach (var viewport in new[] { new Vector2(800, 516), new Vector2(640, 350) })
        {
            const float screenWidth = 1400f;
            rail.ConfigureViewport(viewport, screenWidth);
            var scale = MathF.Min((viewport.Y - 36f) / 480f, (screenWidth * 0.16f - 6f) / 160f);
            mood.Measure(new Vector2(160));
            mood.Arrange(UIBox2.FromDimensions(Vector2.Zero, mood.DesiredSize));
            Assert.That(mood.Size.X, Is.EqualTo(32f * scale).Within(0.01f));
            foreach (var layer in layers)
            {
                Assert.That(layer.Position, Is.EqualTo(Vector2.Zero));
                Assert.That(layer.Size, Is.EqualTo(mood.Size));
            }
        }
    }

    private static void AssertPosition(Robust.Client.UserInterface.Control control, int x, int y)
    {
        Assert.That(control.GetValue<float>(LayoutContainer.MarginLeftProperty), Is.EqualTo(x).Within(0.1f));
        Assert.That(control.GetValue<float>(LayoutContainer.MarginTopProperty), Is.EqualTo(y).Within(0.1f));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void VitalsRetainOriginalSettledAndSparkFrameTimings()
    {
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 100, 0), Is.Zero);
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 100, 0.1), Is.EqualTo(1));
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 100, 0.2), Is.EqualTo(2));
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 100, 100), Is.EqualTo(2));
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 100, 3.99), Is.Zero);
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 100, 4), Is.EqualTo(1));
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 100, 4.4), Is.EqualTo(5));
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 100, 4.5), Is.Zero);
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 10, 0.4), Is.EqualTo(2));
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 10, 0.5), Is.Zero);
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 20, 0.3), Is.EqualTo(1));
        Assert.That(RockhillRail.GaugeAnimationFrame(false, 20, 0.4), Is.Zero);
        Assert.That(RockhillRail.GaugeAnimationFrame(true, 50, 4.4), Is.Zero);

        var cache = IoCManager.Resolve<IResourceCache>();
        foreach (var name in new[] { "vitals-stamina-100-2", "vitals-energy-100-1", "vitals-energy-100-5" })
        {
            var texture = cache.GetResource<TextureResource>($"/Textures/Rockhill/Hud/redmoon/{name}.png").Texture;
            Assert.That(texture.Width, Is.EqualTo(26), name);
            Assert.That(texture.Height, Is.EqualTo(64), name);
        }
    }
    [Test]
    [RunOnSide(Side.Server)]
    public void HandIndicatorReadsRealActiveHandWhenSwitched()
    {
        var human = SSpawn("MobHuman");
        var hands = SEntMan.System<SharedHandsSystem>();
        var left = hands.EnumerateHands(human).Single(id =>
            hands.TryGetHand(human, id, out var hand) && hand.Value.Location == HandLocation.Left);
        var right = hands.EnumerateHands(human).Single(id =>
            hands.TryGetHand(human, id, out var hand) && hand.Value.Location == HandLocation.Right);

        hands.SetActiveHand(human, left);
        Assert.That(RockhillRail.ReadHandIndicators(hands, human).Active, Is.EqualTo(HandLocation.Left));
        hands.SetActiveHand(human, right);
        Assert.That(RockhillRail.ReadHandIndicators(hands, human).Active, Is.EqualTo(HandLocation.Right));
        Assert.That(RockhillRail.ReadHandIndicators(hands, human).Left, Is.Null);
        Assert.That(RockhillRail.ReadHandIndicators(hands, human).Right, Is.Null);
    }

    [Test]
    [RunOnSide(Side.Client)]
    public void HandArtKeepsItsOriginalPositionsWithoutInput()
    {
        using var rail = new RockhillRail();
        rail.ConfigureViewport(new Vector2(800, 516), 1400f);
        var modes = rail.FindControl<LayoutContainer>("Modes");
        var left = modes.Children.Single(child => child.Name == "Hand_l");
        var right = modes.Children.Single(child => child.Name == "Hand_r");
        AssertPosition(left, 48, 224);
        AssertPosition(right, 80, 224);
        foreach (var hand in new[] { left, right })
        {
            Assert.That(hand.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
            var textures = hand.Children.OfType<TextureRect>().ToArray();
            var icon = textures.Single(control => control.Name is "HandItemIcon_l" or "HandItemIcon_r");
            Assert.That(textures.Count(control => control != icon), Is.EqualTo(2));
            Assert.That(icon.Visible, Is.False);
            Assert.That(icon.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
            Assert.That(hand.Children.OfType<SpriteView>().Count(), Is.EqualTo(1));
        }
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void RockhillPresentationZoomStillUsesTheSameClientProjectionForClicks()
    {
        using var view = new ScalingViewport
        {
            ViewportSize = new Vector2i(672, 480),
        };
        var bounds = new Vector2(1100, 720);
        view.Measure(bounds);
        view.Arrange(UIBox2.FromDimensions(Vector2.Zero, bounds));
        var localPixel = new Vector2(450, 310);
        var localCenter = new Vector2(336, 240);
        var matrixBefore = view.GetLocalToScreenMatrix();
        var origin = Vector2.Transform(localCenter, matrixBefore);
        var initial = Vector2.Transform(localPixel, matrixBefore);
        var initialOutput = view.GetDrawBox();

        view.PresentationZoom = 1.2f;
        var matrixAfter = view.GetLocalToScreenMatrix();
        var zoomed = Vector2.Transform(localPixel, matrixAfter);
        var zoomedOrigin = Vector2.Transform(localCenter, matrixAfter);
        var zoomedOutput = view.GetDrawBox();
        Assert.That(zoomedOutput.Width, Is.EqualTo(1.2f * initialOutput.Width).Within(1f));
        Assert.That(Vector2.Distance(zoomedOrigin, origin), Is.LessThanOrEqualTo(1f));
        Assert.That(Vector2.Distance(zoomed, zoomedOrigin),
            Is.EqualTo(Vector2.Distance(initial, origin) * 1.2f).Within(1f));
        Assert.That(Matrix3x2.Invert(matrixAfter, out var inverse), Is.True);
        Assert.That(Vector2.Distance(Vector2.Transform(zoomed, inverse), localPixel), Is.LessThan(0.01f));
        Assert.That(view.ViewportSize, Is.EqualTo(new Vector2i(672, 480)));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void DockMatteStaysOutsideTheArtAndClampsTheFooterFade()
    {
        Assert.That(RockhillDockBacking.PaddingBounds(1594, 208, 1200), Is.EqualTo((208f, 1408f)));
        Assert.That(RockhillDockBacking.PaddingBounds(480, 0, 480), Is.EqualTo((0f, 480f)));
        Assert.That(RockhillDockBacking.PaddingBounds(120, -8, 180), Is.EqualTo((0f, 120f)));
        Assert.That(RockhillDockBacking.FooterFadeHeight(186, 400), Is.EqualTo(30f));
        Assert.That(RockhillDockBacking.FooterFadeHeight(6, 400), Is.EqualTo(6f));
        Assert.That(RockhillDockBacking.FooterFadeHeight(0, 400), Is.EqualTo(0f));

        var cache = IoCManager.Resolve<IResourceCache>();
        var feint = cache.GetResource<TextureResource>("/Textures/Rockhill/Hud/redmoon/mode-feint-stone.png").Texture;
        Assert.That(feint.Width, Is.EqualTo(32));
        Assert.That(feint.Height, Is.EqualTo(32));
    }
    [Test]
    [RunOnSide(Side.Client)]
    public void AlternateIntentSelectionChangesOnlyTheLocalTileAndClosesTheList()
    {
        using var rail = new RockhillRail();
        var modes = rail.FindControl<LayoutContainer>("Modes");
        var menu = (LayoutContainer) modes.Children.Single(child => child.Name == "AlternateIntentMenu");
        var button = modes.Children.Single(child => child.Name == "Mode_feint");
        var tile = button.Children.OfType<TextureRect>().Single();
        var cache = IoCManager.Resolve<IResourceCache>();

        Assert.That(rail.SelectedAlternateIntent, Is.EqualTo("feint"));
        Assert.That(rail.AlternateIntentMenuOpen, Is.False);
        Assert.That(menu.MouseFilter, Is.EqualTo(Robust.Client.UserInterface.Control.MouseFilterMode.Ignore));
        Assert.That(tile.Texture, Is.SameAs(cache.GetResource<TextureResource>(
            "/Textures/Rockhill/Hud/redmoon/mode-feint-stone.png").Texture));

        rail.ToggleAlternateIntentMenu();
        Assert.That(rail.AlternateIntentMenuOpen, Is.True);
        var names = menu.Children.Select(child => child.Name);
        Assert.That(names, Is.EquivalentTo(new[] { "Alt_feint", "Alt_defend", "Alt_guard", "Alt_aimed",
            "Alt_strong", "Alt_swift", "Alt_weak", "Alt_special" }));
        Assert.That(rail.SelectAlternateIntent("unknown"), Is.False);
        Assert.That(rail.SelectAlternateIntent("guard"), Is.True);
        Assert.That(rail.SelectedAlternateIntent, Is.EqualTo("guard"));
        Assert.That(rail.AlternateIntentMenuOpen, Is.False);
        Assert.That(tile.Texture, Is.SameAs(cache.GetResource<TextureResource>(
            "/Textures/Rockhill/Hud/redmoon/alt-guard-selected.png").Texture));

        rail.ToggleAlternateIntentMenu();
        Assert.That(rail.SelectedAlternateIntent, Is.EqualTo("guard"));
        Assert.That(rail.SelectAlternateIntent("feint"), Is.True);
        Assert.That(rail.AlternateIntentMenuOpen, Is.False);
    }
}
