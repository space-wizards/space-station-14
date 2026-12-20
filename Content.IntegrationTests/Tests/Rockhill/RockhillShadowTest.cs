using System.Numerics;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Content.Client.Graphics;
using Content.Client.Stealth;
using Content.Client.Rockhill;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Rockhill;
using Content.Shared.Weapons.Ranged.Events;
using SpriteSystem = Robust.Client.GameObjects.SpriteSystem;
using SpriteComponent = Robust.Client.GameObjects.SpriteComponent;
using Content.Server.Rockhill;
using Content.Server.Stealth;
using Content.Shared.Stealth.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Light;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillShadowTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public void RedmoonSkillAllowsDimmerShadowsAndShortensFade()
    {
        Assert.That(RockhillSneakSystem.ShouldHide(0.273f, 0, false), Is.True, "Live shadow below Medical.");
        Assert.That(RockhillSneakSystem.ShouldHide(0.387f, 0, false), Is.False, "Lit Dev lane.");
        Assert.That(RockhillSneakSystem.ShouldHide(0.449f, 0, false), Is.False, "Live observer lane.");
        Assert.That(RockhillSneakSystem.ShouldHide(0.31f, 0, false), Is.False);
        Assert.That(RockhillSneakSystem.ShouldHide(0.31f, 0, true), Is.True, "Keep hysteresis near the edge.");
        Assert.That(RockhillSneakSystem.ShouldHide(0.35f, 0, false), Is.False);
        Assert.That(RockhillSneakSystem.ShouldHide(0.35f, 4, false), Is.True);
        Assert.That(RockhillSneakSystem.ShouldHide(1f, 10, true), Is.False);
        Assert.That(RockhillSneakTuning.FadeInSeconds(0), Is.EqualTo(5f));
        Assert.That(RockhillSneakTuning.FadeInSeconds(4), Is.LessThan(2f));
        Assert.That(RockhillSneakTuning.FadeInSeconds(10), Is.GreaterThan(0f));
        Assert.That(RockhillSneakTuning.OwnerOpacityPercent(1f, 10), Is.EqualTo(100));
        Assert.That(RockhillSneakTuning.OwnerOpacityPercent(0.98f, 0), Is.EqualTo(99));
        Assert.That(RockhillSneakTuning.OwnerOpacityPercent(0.55f, 0), Is.InRange(70, 90));
        Assert.That(RockhillSneakTuning.OwnerOpacityPercent(0f, 0), Is.EqualTo(38));
        Assert.That(RockhillSneakTuning.OwnerOpacityPercent(0f, 10), Is.EqualTo(28));
        Assert.That(RockhillSneakTuning.ObserverConcealedOpacity(0), Is.EqualTo(0.22f).Within(0.001f));
        Assert.That(RockhillSneakTuning.ObserverConcealedOpacity(10), Is.EqualTo(0.05f).Within(0.001f));
        Assert.That(RockhillSneakTuning.ObserverHideSeconds(10), Is.LessThan(RockhillSneakTuning.ObserverHideSeconds(0)));
    }

    [Test]
    public async Task DevHubHasMeasurableTileLighting()
    {
#if !DEBUG
        Assert.Ignore("The server light tree is a local Debug default.");
#endif
        var map = await Pair.LoadTestMap(new("/Maps/Test/dev_map.yml"));
        await RunTicks(15);
        var readings = new System.Text.StringBuilder();
        await Server.WaitAssertion(() =>
        {
            var xforms = Server.System<SharedTransformSystem>();
            var lights = Server.System<LightLevelSystem>();
            var grid = EntityUid.Invalid;
            var grids = Server.System<SharedMapSystem>().GetAllGrids(map.MapId);
            foreach (var candidate in grids)
            {
                if (SEntMan.GetComponent<MetaDataComponent>(candidate).EntityName == "Dev")
                    grid = candidate.Owner;
            }

            Assert.That(grid.IsValid(), Is.True, "Dev hub grid not found.");
            var belowMedical = xforms.ToMapCoordinates(new EntityCoordinates(grid, 28.9f, 21.45f));
            Assert.That(lights.TryCalculateLightLevel(belowMedical, out var medicalLevel), Is.True);
            readings.AppendLine(FormattableString.Invariant($"Below Medical (28.9,21.45) level={medicalLevel:F3}, observer concealed={RockhillSneakSystem.ShouldHide(medicalLevel, 0, false)}"));
            for (var y = 20.5f; y <= 25.5f; y++)
            {
                for (var x = 29.5f; x <= 34.5f; x++)
                {
                    var cell = xforms.ToMapCoordinates(new EntityCoordinates(grid, x, y));
                    Assert.That(lights.TryCalculateLightLevel(cell, out var level), Is.True);
                    // These cells in the same hub bracket the old and new novice cutoffs.
                    if (x == 32.5f && y == 21.5f)
                        Assert.That(RockhillSneakSystem.ShouldHide(level, 0, false), Is.True, "Dim edge should work for a novice.");
                    if (x == 33.5f && y == 21.5f)
                        Assert.That(RockhillSneakSystem.ShouldHide(level, 0, false), Is.False, "Directly lit tile must still reveal a novice.");
                    readings.Append(FormattableString.Invariant($"{x:F1},{y:F1}={level:F3}  "));
                }
                readings.AppendLine();
            }
        });
        TestContext.Out.WriteLine(readings.ToString());
    }

    [Test]
    public async Task ConcealmentHidesOnlyTheOtherBodyAndRestoresOnReveal()
    {
#if !DEBUG
        Assert.Ignore("The server light tree is a local Debug default.");
#endif
        EntityUid remote = default;
        NetEntity remoteNet = default;
        await Server.WaitPost(() =>
        {
            Server.System<SharedMapSystem>().SetAmbientLight(MapId, Color.Black);
            var pos = Server.System<SharedTransformSystem>().GetMapCoordinates(SPlayer).Position;
            remote = SEntMan.Spawn("MobHuman", new MapCoordinates(pos + new Vector2(0.3f, 0), MapId));
            remoteNet = SEntMan.GetNetEntity(remote);
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, new RockhillSneakActionEvent());
            SEntMan.EventBus.RaiseLocalEvent(remote, new RockhillSneakActionEvent());
        });

        await RunTicks(40);
        var remoteClient = ToClient(remoteNet);
        await Server.WaitAssertion(() =>
        {
            Assert.That(RockhillConcealmentComponent.IsConcealed(SEntMan, SPlayer), Is.True);
            Assert.That(RockhillConcealmentComponent.IsConcealed(SEntMan, remote), Is.True);
        });
        await Client.WaitAssertion(() =>
        {
            Assert.That(RockhillConcealmentComponent.IsConcealed(CEntMan, remoteClient), Is.True,
                "Deep concealment must be networked to observers independently of owner opacity.");
            Assert.That(CEntMan.GetComponent<SpriteComponent>(CPlayer).Visible, Is.True,
                "The owner should still draw their own partially transparent sprite.");
            Assert.That(CEntMan.GetComponent<SpriteComponent>(remoteClient).Visible, Is.True,
                "Deep concealment must not disable the observer's sprite.");
            Assert.That(Client.System<RockhillConcealmentSystem>().GetObserverOpacity(remoteClient),
                Is.EqualTo(RockhillSneakTuning.ObserverConcealedOpacity(0)).Within(0.001f));
        });

        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(ServerSession, remote));
        await RunTicks(12);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.GetComponent<SpriteComponent>(remoteClient).Visible, Is.True);
            Assert.That(CEntMan.GetComponent<SpriteComponent>(CPlayer).Visible, Is.True);
            Assert.That(Client.System<RockhillConcealmentSystem>().GetObserverOpacity(CPlayer),
                Is.EqualTo(RockhillSneakTuning.ObserverConcealedOpacity(0)).Within(0.001f));
        });

        await Server.WaitPost(() => SEntMan.EventBus.RaiseLocalEvent(SPlayer, new SelfBeforeGunShotEvent(SPlayer, default, [])));
        await RunTicks(15);
        await Client.WaitAssertion(() =>
        {
            Assert.That(RockhillConcealmentComponent.IsConcealed(CEntMan, CPlayer), Is.False);
            Assert.That(CEntMan.GetComponent<SpriteComponent>(CPlayer).Visible, Is.True,
                "An attack must make the concealed actor visible to the observer.");
        });

        await Server.WaitPost(() =>
        {
            Server.PlayerMan.SetAttachedEntity(ServerSession, SPlayer);
            Server.System<SharedMapSystem>().SetAmbientLight(MapId, Color.White);
        });
        await RunTicks(30);
        await Client.WaitAssertion(() =>
        {
            Assert.That(RockhillConcealmentComponent.IsConcealed(CEntMan, remoteClient), Is.False);
            Assert.That(CEntMan.GetComponent<SpriteComponent>(remoteClient).Visible, Is.True,
                "Light must also make the concealed actor visible to the observer.");
        });
    }

    [Test]
    public async Task DebugShadowConcealsAndLightReveals()
    {
#if !DEBUG
        Assert.Ignore("The server light tree is a local Debug default.");
#endif
        EntityUid occluderUid = default;
        await Server.WaitAssertion(() =>
        {
            Server.System<SharedMapSystem>().SetAmbientLight(MapId, Color.Black);
            var pos = Server.System<SharedTransformSystem>().GetMapCoordinates(SPlayer).Position;
            var lightUid = SEntMan.Spawn(null, new MapCoordinates(pos - new Vector2(2, 0), MapId));
            var light = SEntMan.AddComponent<PointLightComponent>(lightUid);
            var lights = Server.System<PointLightSystem>();
            lights.SetRadius(lightUid, 7f, light);
            lights.SetCastShadows(lightUid, true, light);
            lights.SetColor(lightUid, Color.White, light);
            lights.SetEnergy(lightUid, 1.5f, light);
            occluderUid = SEntMan.Spawn(null, new MapCoordinates(pos - new Vector2(1, 0), MapId));
            var occluder = SEntMan.AddComponent<OccluderComponent>(occluderUid);
            Server.System<ServerOccluderSystem>().SetPolygon(occluderUid,
                [new(-0.2f, -1f), new(0.2f, -1f), new(0.2f, 1f), new(-0.2f, 1f)], occluder);
        });
        await RunTicks(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<LightLevelSystem>().TryCalculateLightLevel(SPlayer, out var lux), Is.True);
            Assert.That(lux, Is.LessThan(0.18f));
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, new Content.Shared.Rockhill.RockhillSneakActionEvent());
        });

        await RunTicks(60);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.GetComponent<RockhillCharacterStatsComponent>(CPlayer).SneakConcealed, Is.True);
            Assert.That(Client.System<SpriteSystem>().TryGetPostShader(CPlayer, ContentPostShaderIds.Stealth, out var shader), Is.True);
            Assert.That(shader.GetScreenTexture, Is.False, "The owner silhouette must use real alpha, not a screen copy.");
            var opacity = Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer);
            Assert.That(opacity, Is.GreaterThan(RockhillSneakTuning.OwnerMinOpacity).And.LessThan(1f));
        });
        await RunTicks(150);
        await Client.WaitAssertion(() => Assert.That(
            Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer),
            Is.EqualTo(RockhillSneakTuning.OwnerOpacityPercent(0f, 0) / 100f).Within(0.001f)));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<InStealthComponent>(SPlayer), Is.True);
            Assert.That(Server.System<ServerStealthSystem>().GetVisibility(SPlayer), Is.LessThan(0.70f));
            SEntMan.DeleteEntity(occluderUid);
            Assert.That(Server.System<LightLevelSystem>().TryCalculateLightLevel(SPlayer, out var lux), Is.True);
            Assert.That(lux, Is.GreaterThan(RockhillSneakTuning.LightThreshold(0, true)).And.LessThan(1f));
        });

        // Penumbra is visibly translucent to the owner but does not grant gameplay concealment.
        await RunTicks(30);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<InStealthComponent>(SPlayer), Is.False));
        await Client.WaitAssertion(() =>
        {
            var stats = CEntMan.GetComponent<RockhillCharacterStatsComponent>(CPlayer);
            Assert.That(stats.SneakConcealed, Is.False);
            Assert.That(stats.SneakOwnerOpacityPercent, Is.InRange(50, 95));
            Assert.That(Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer), Is.EqualTo(stats.SneakOwnerOpacityPercent / 100f).Within(0.01f));
        });

        // Test recovery after attacking from penumbra, with Sneak still active.
        await Server.WaitPost(() =>
        {
            var attack = new SelfBeforeGunShotEvent(SPlayer, default, []);
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, attack);
        });
        await RunTicks(30);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.GetComponent<RockhillCharacterStatsComponent>(CPlayer).SneakOwnerOpacityPercent, Is.EqualTo(100));
            Assert.That(Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer), Is.EqualTo(1f));
        });
        await RunTicks(220);
        await Client.WaitAssertion(() => Assert.That(
            Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer), Is.LessThan(1f)));

        await Server.WaitPost(() => Server.System<SharedMapSystem>().SetAmbientLight(MapId, Color.White));
        await RunTicks(30);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<InStealthComponent>(SPlayer), Is.False));
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.GetComponent<RockhillCharacterStatsComponent>(CPlayer).SneakConcealed, Is.False);
            Assert.That(Client.System<SpriteSystem>().HasPostShader(CPlayer, ContentPostShaderIds.Stealth), Is.False);
        });
    }
}
