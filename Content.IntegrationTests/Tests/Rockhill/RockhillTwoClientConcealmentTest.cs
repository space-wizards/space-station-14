using Content.Client.IoC;
using Content.Client.Parallax.Managers;
using Content.Client.Stealth;
using Content.Client.Rockhill;
using Content.Client.Graphics;
using Content.IntegrationTests.Tests.Interaction;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Rockhill;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Client;
using Robust.Shared;
using Robust.Client.GameObjects;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.IoC;
using Robust.Shared.Light;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillTwoClientConcealmentTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [TestCase(false, 0)]
    [TestCase(false, 10)]
    [TestCase(true, 0)]
    [EnsureCVar(Side.Server, typeof(CVars), nameof(CVars.NetPVS), true)]
    public async Task IndependentOwnerAndObserverWithPvs(bool onDev, int skill)
    {
#if !DEBUG
        Assert.Ignore("The server light tree is a local Debug default.");
#endif
        var options = new RobustIntegrationTest.ClientIntegrationOptions
        {
            ContentStart = true,
            LoadTestAssembly = false,
            FailureLogLevel = LogLevel.Error,
            ContentAssemblies = PoolManager.Instance.ClientAssemblies,
            Options = new GameControllerOptions { LoadConfigAndUserData = false },
        };
        options.BeforeStart += () =>
            IoCManager.Resolve<IModLoader>().SetModuleBaseCallbacks(new ClientModuleTestingCallbacks
            {
                ClientBeforeIoC = () => IoCManager.Register<IParallaxManager, DummyParallaxManager>(true),
            });
        using var observer = new RobustIntegrationTest.ClientIntegrationInstance(options);
        await observer.Connect(Server);

        async Task TickBoth(int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                await RunTicks(1);
                await observer.WaitRunTicks(1);
            }
        }

        MapId? loadedMapId = null;
        EntityCoordinates originalPosition = default;
        try
        {
            await TickBoth(50);
            Assert.That(observer.Session, Is.Not.Null);
            Assert.That(observer.Session!.UserId, Is.Not.EqualTo(ClientSession.UserId));

            NetEntity observerBody = default;
            NetEntity neighborNet = default;
            await Server.WaitPost(() =>
            {
                var pos = SEntMan.GetComponent<TransformComponent>(SPlayer).Coordinates;
                if (onDev)
                {
                    var loader = Server.System<MapLoaderSystem>();
                    var opts = DeserializationOptions.Default with { InitializeMaps = true };
                    Assert.That(loader.TryLoadMap(new("/Maps/Test/dev_map.yml"), out var map, out var grids, opts), Is.True);
                    loadedMapId = map!.Value.Comp.MapId;
                    var grid = EntityUid.Invalid;
                    foreach (var candidate in grids!)
                    {
                        if (SEntMan.GetComponent<MetaDataComponent>(candidate).EntityName == "Dev")
                            grid = candidate.Owner;
                    }

                    Assert.That(grid.IsValid(), Is.True, "Dev hub grid not found.");
                    originalPosition = pos;
                    pos = new EntityCoordinates(grid, 28.9f, 21.45f);
                    Server.System<SharedTransformSystem>().SetCoordinates(SPlayer, pos);
                }
                else
                {
                    Server.System<SharedMapSystem>().SetAmbientLight(MapId, new Color(0.273f, 0.273f, 0.273f));
                }

                var watcher = SEntMan.SpawnAttachedTo("MobHuman", pos.Offset(new System.Numerics.Vector2(0.3f, 0)));
                var neighbor = SEntMan.SpawnAttachedTo("MobHuman", pos.Offset(new System.Numerics.Vector2(0.0f, 0.3f)));
                observerBody = SEntMan.GetNetEntity(watcher);
                neighborNet = SEntMan.GetNetEntity(neighbor);
                Server.PlayerMan.SetAttachedEntity(Server.PlayerMan.GetSessionById(observer.Session.UserId), watcher);
            });

            await TickBoth(24);
            var targetNet = Player;
            await observer.WaitAssertion(() =>
            {
                Assert.That(observer.EntMan.TryGetEntity(observerBody, out var watcher), Is.True);
                Assert.That(observer.ResolveDependency<Robust.Client.Player.IPlayerManager>().LocalEntity, Is.EqualTo(watcher));
                Assert.That(observer.EntMan.TryGetEntity(targetNet, out var other), Is.True);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other!.Value).Visible, Is.True);
            });

            await Server.WaitAssertion(() =>
            {
                var lights = Server.System<LightLevelSystem>();
                Assert.That(lights.TryCalculateLightLevel(SPlayer, out var level), Is.True);
                if (!onDev)
                    Assert.That(level, Is.EqualTo(0.273f).Within(0.001f), "Reproduce the live server reading.");
                Assert.That(level, Is.LessThanOrEqualTo(RockhillSneakTuning.LightThreshold(0, false)));
                SEntMan.GetComponent<Content.Server.Rockhill.RockhillSneakComponent>(SPlayer).Skill = skill;
                SEntMan.EventBus.RaiseLocalEvent(SPlayer, new RockhillSneakActionEvent());
            });

            var minimum = RockhillSneakTuning.ObserverConcealedOpacity(skill);
            var seen = false;
            for (var i = 0; i < 40 && !seen; i++)
            {
                await TickBoth(1);
                await observer.WaitPost(() =>
                {
                    var other = observer.EntMan.GetEntity(targetNet);
                    seen = RockhillConcealmentComponent.IsConcealed(observer.EntMan, other);
                });
            }

            Assert.That(seen, Is.True);
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                var sprites = observer.System<SpriteSystem>();
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.GreaterThan(minimum + 0.05f));
                Assert.That(sprites.HasPostShader(other, ContentPostShaderIds.RockhillObserverFade), Is.True);
                Assert.That(sprites.HasPostShader(other, ContentPostShaderIds.Stealth), Is.False,
                    "The ordinary cloak shader must not tint or distort the observer fade.");
            });

            await TickBoth(skill == 10 ? 5 : 10);
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.InRange(minimum + 0.01f, 0.95f));
            });

            await TickBoth(35);
            await Server.WaitAssertion(() =>
                Assert.That(RockhillConcealmentComponent.IsConcealed(SEntMan, SPlayer), Is.True));
            await Client.WaitAssertion(() =>
            {
                Assert.That(CEntMan.GetComponent<SpriteComponent>(CPlayer).Visible, Is.True);
                Assert.That(Client.System<ClientStealthSystem>().GetRockhillOwnerOpacity(CPlayer), Is.LessThan(1f));
            });
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                Assert.That(RockhillConcealmentComponent.IsConcealed(observer.EntMan, other), Is.True);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.EqualTo(minimum).Within(0.001f));
                var neighbor = observer.EntMan.GetEntity(neighborNet);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(neighbor).Visible, Is.True,
                    "A different non-sneaking person in the same area must still draw.");
            });

            // From fully hidden, making the room bright starts a regular fade-in.
            // Re-darkening before it finishes must reverse that same sprite, not flash opaque.
            var revealMapId = loadedMapId ?? MapId;
            await Server.WaitPost(() => Server.System<SharedMapSystem>().SetAmbientLight(revealMapId, Color.White));
            var revealed = false;
            for (var i = 0; i < 30 && !revealed; i++)
            {
                await TickBoth(1);
                await observer.WaitPost(() =>
                {
                    var other = observer.EntMan.GetEntity(targetNet);
                    revealed = !RockhillConcealmentComponent.IsConcealed(observer.EntMan, other);
                });
            }
            Assert.That(revealed, Is.True);
            await TickBoth(2);
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.InRange(minimum + 0.01f, 0.90f));
            });

            await Server.WaitPost(() => Server.System<SharedMapSystem>().SetAmbientLight(revealMapId, Color.Black));
            await TickBoth(42);
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                Assert.That(RockhillConcealmentComponent.IsConcealed(observer.EntMan, other), Is.True);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.EqualTo(minimum).Within(0.001f));
            });

            await Server.WaitPost(() => SEntMan.EventBus.RaiseLocalEvent(SPlayer, new SelfBeforeGunShotEvent(SPlayer, default, [])));
            await TickBoth(9);
            await observer.WaitAssertion(() =>
            {
                var other = observer.EntMan.GetEntity(targetNet);
                Assert.That(RockhillConcealmentComponent.IsConcealed(observer.EntMan, other), Is.False);
                Assert.That(observer.EntMan.GetComponent<SpriteComponent>(other).Visible, Is.True);
                Assert.That(observer.System<RockhillConcealmentSystem>().GetObserverOpacity(other), Is.EqualTo(1f));
            });
        }
        finally
        {
            await observer.WaitPost(() => ((Robust.Shared.Network.IClientNetManager) observer.NetMan).ClientDisconnect("test complete"));
            await TickBoth(5);
            if (loadedMapId is {} mapId)
            {
                await Server.WaitPost(() =>
                {
                    if (originalPosition.IsValid(SEntMan))
                        Server.System<SharedTransformSystem>().SetCoordinates(SPlayer, originalPosition);
                    Server.System<SharedMapSystem>().DeleteMap(mapId);
                });
                await RunTicks(5);
            }
        }
    }
}
