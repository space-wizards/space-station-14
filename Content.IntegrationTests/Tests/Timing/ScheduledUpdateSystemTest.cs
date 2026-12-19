using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Timing.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.Timing;

[TestFixture]
[TestOf(typeof(ScheduledUpdateSystem))]
public sealed class ScheduledUpdateSystemTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: ScheduledBatteryTestDummy
  components:
  - type: Battery
    maxCharge: 100
    startingCharge: 100
  - type: BatterySelfRecharger
    autoRechargeRate: 100
    autoRechargePauseTime: 0.3
";

    [Test]
    public async Task TestOrderRescheduleCancelAndMultiComponent()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var mapSys = server.System<SharedMapSystem>();
        var scheduler = server.System<ScheduledUpdateSystem>();
        var testSys = server.System<TestScheduledUpdateSystem>();

        EntityUid entA = default;
        EntityUid entB = default;
        EntityUid entC = default;
        EntityUid entCancelled = default;
        EntityUid entMulti = default;

        await server.WaitAssertion(() =>
        {
            testSys.AlphaFired.Clear();
            testSys.BetaFired.Clear();

            mapSys.CreateMap(out var mapId);
            var coords = new MapCoordinates(0, 0, mapId);
            var now = timing.CurTime;

            entA = entMan.Spawn(null, coords);
            entB = entMan.Spawn(null, coords);
            entC = entMan.Spawn(null, coords);
            entCancelled = entMan.Spawn(null, coords);
            entMulti = entMan.Spawn(null, coords);

            entMan.AddComponent<TestScheduledAlphaComponent>(entA);
            entMan.AddComponent<TestScheduledAlphaComponent>(entB);
            entMan.AddComponent<TestScheduledAlphaComponent>(entC);
            entMan.AddComponent<TestScheduledAlphaComponent>(entCancelled);
            entMan.AddComponent<TestScheduledAlphaComponent>(entMulti);
            entMan.AddComponent<TestScheduledBetaComponent>(entMulti);

            scheduler.Schedule<TestScheduledAlphaComponent>(entC, now + TimeSpan.FromSeconds(1.2));
            scheduler.Schedule<TestScheduledAlphaComponent>(entA, now + TimeSpan.FromSeconds(0.8));
            scheduler.Schedule<TestScheduledAlphaComponent>(entB, now + TimeSpan.FromSeconds(0.2));
            scheduler.Schedule<TestScheduledAlphaComponent>(entCancelled, now + TimeSpan.FromSeconds(0.2));

            // Reschedule entA earlier and entB later to exercise lazy heap invalidation.
            scheduler.Schedule<TestScheduledAlphaComponent>(entA, now + TimeSpan.FromSeconds(0.2));
            scheduler.Schedule<TestScheduledAlphaComponent>(entB, now + TimeSpan.FromSeconds(0.6));
            Assert.That(scheduler.Cancel<TestScheduledAlphaComponent>(entCancelled), Is.True);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entCancelled), Is.False);

            scheduler.Schedule<TestScheduledAlphaComponent>(entMulti, now + TimeSpan.FromSeconds(0.2));
            scheduler.Schedule<TestScheduledBetaComponent>(entMulti, now + TimeSpan.FromSeconds(0.6));
        });

        await Pair.RunSeconds(0.35f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired, Is.EquivalentTo(new[] { entA, entMulti }));
            Assert.That(testSys.BetaFired, Is.Empty);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entA), Is.False);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entB), Is.True);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entC), Is.True);
            Assert.That(scheduler.IsScheduled<TestScheduledBetaComponent>(entMulti), Is.True);
        });

        await Pair.RunSeconds(0.4f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired, Is.EqualTo(new[] { entA, entMulti, entB }).Or.EqualTo(new[] { entMulti, entA, entB }));
            Assert.That(testSys.BetaFired, Is.EqualTo(new[] { entMulti }));
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entC), Is.True);
        });

        await Pair.RunSeconds(0.6f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired[^1], Is.EqualTo(entC));
            Assert.That(testSys.AlphaFired, Has.Count.EqualTo(4));
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entC), Is.False);
        });
    }

    [Test]
    public async Task TestPauseUnpauseDeleteAndSelfReschedule()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        var mapSys = server.System<SharedMapSystem>();
        var metaSys = server.System<MetaDataSystem>();
        var scheduler = server.System<ScheduledUpdateSystem>();
        var testSys = server.System<TestScheduledUpdateSystem>();

        EntityUid entPauseAfter = default;
        EntityUid entPauseBefore = default;
        EntityUid entDeleted = default;
        EntityUid entRepeat = default;

        await server.WaitAssertion(() =>
        {
            testSys.AlphaFired.Clear();
            testSys.BetaFired.Clear();

            mapSys.CreateMap(out var mapId);
            var coords = new MapCoordinates(0, 0, mapId);
            var now = timing.CurTime;

            entPauseAfter = entMan.Spawn(null, coords);
            entPauseBefore = entMan.Spawn(null, coords);
            entDeleted = entMan.Spawn(null, coords);
            entRepeat = entMan.Spawn(null, coords);

            entMan.AddComponent<TestScheduledAlphaComponent>(entPauseAfter);
            entMan.AddComponent<TestScheduledAlphaComponent>(entPauseBefore);
            entMan.AddComponent<TestScheduledAlphaComponent>(entDeleted);
            var repeatComp = entMan.AddComponent<TestScheduledAlphaComponent>(entRepeat);
            repeatComp.RemainingRepeats = 1;
            repeatComp.RepeatDelay = TimeSpan.FromSeconds(0.2);

            scheduler.Schedule<TestScheduledAlphaComponent>(entPauseAfter, now + TimeSpan.FromSeconds(0.3));
            metaSys.SetEntityPaused(entPauseAfter, true);

            metaSys.SetEntityPaused(entPauseBefore, true);
            scheduler.Schedule<TestScheduledAlphaComponent>(entPauseBefore, now + TimeSpan.FromSeconds(0.3));

            scheduler.Schedule<TestScheduledAlphaComponent>(entDeleted, now + TimeSpan.FromSeconds(0.2));
            entMan.DeleteEntity(entDeleted);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entDeleted), Is.False);

            scheduler.Schedule<TestScheduledAlphaComponent>(entRepeat, now + TimeSpan.FromSeconds(0.15));
        });

        await Pair.RunSeconds(0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired, Is.EqualTo(new[] { entRepeat, entRepeat }));
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entPauseAfter), Is.True);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entPauseBefore), Is.True);

            metaSys.SetEntityPaused(entPauseAfter, false);
            metaSys.SetEntityPaused(entPauseBefore, false);
        });

        await Pair.RunSeconds(0.15f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired, Does.Not.Contain(entPauseAfter));
            Assert.That(testSys.AlphaFired, Does.Not.Contain(entPauseBefore));
        });

        await Pair.RunSeconds(0.3f);

        await server.WaitAssertion(() =>
        {
            Assert.That(testSys.AlphaFired, Does.Contain(entPauseAfter));
            Assert.That(testSys.AlphaFired, Does.Contain(entPauseBefore));
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entPauseAfter), Is.False);
            Assert.That(scheduler.IsScheduled<TestScheduledAlphaComponent>(entPauseBefore), Is.False);
        });
    }

    [Test]
    public async Task TestBatteryScheduledCooldownAndFullTransition()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var batterySys = server.System<SharedBatterySystem>();
        var scheduler = server.System<ScheduledUpdateSystem>();

        EntityUid batteryUid = default;

        await server.WaitAssertion(() =>
        {
            mapSys.CreateMap(out var mapId);
            batteryUid = entMan.Spawn("ScheduledBatteryTestDummy", new MapCoordinates(0, 0, mapId));
        });

        await Pair.RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            var battery = entMan.GetComponent<BatteryComponent>(batteryUid);

            Assert.That(battery.State, Is.EqualTo(BatteryState.Full));
            Assert.That(scheduler.IsScheduled<BatteryComponent>(batteryUid), Is.False);
            Assert.That(scheduler.IsScheduled<BatterySelfRechargerComponent>(batteryUid), Is.False);

            Assert.That(batterySys.TryUseCharge(batteryUid, 50f), Is.True);
            Assert.That(battery.State, Is.EqualTo(BatteryState.Neither));
            Assert.That(battery.ChargeRate, Is.EqualTo(0f));
            Assert.That(scheduler.IsScheduled<BatterySelfRechargerComponent>(batteryUid), Is.True);
            Assert.That(scheduler.IsScheduled<BatteryComponent>(batteryUid), Is.False);
        });

        await Pair.RunSeconds(0.4f);

        await server.WaitAssertion(() =>
        {
            var battery = entMan.GetComponent<BatteryComponent>(batteryUid);
            Assert.That(battery.ChargeRate, Is.EqualTo(100f));
            Assert.That(scheduler.IsScheduled<BatterySelfRechargerComponent>(batteryUid), Is.False);
            Assert.That(scheduler.IsScheduled<BatteryComponent>(batteryUid), Is.True);
        });

        await Pair.RunSeconds(0.6f);

        await server.WaitAssertion(() =>
        {
            var battery = entMan.GetComponent<BatteryComponent>(batteryUid);
            Assert.That(battery.State, Is.EqualTo(BatteryState.Full));
            Assert.That(batterySys.GetCharge(batteryUid).Charge, Is.EqualTo(100f));
            Assert.That(scheduler.IsScheduled<BatteryComponent>(batteryUid), Is.False);
            Assert.That(scheduler.IsScheduled<BatterySelfRechargerComponent>(batteryUid), Is.False);
        });
    }
}

[RegisterComponent]
public sealed partial class TestScheduledAlphaComponent : Component
{
    public int RemainingRepeats;
    public TimeSpan RepeatDelay;
}

[RegisterComponent]
public sealed partial class TestScheduledBetaComponent : Component;

public sealed partial class TestScheduledUpdateSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ScheduledUpdateSystem _scheduler = default!;

    public readonly List<EntityUid> AlphaFired = new();
    public readonly List<EntityUid> BetaFired = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TestScheduledAlphaComponent, ScheduledUpdateEvent<TestScheduledAlphaComponent>>(OnAlpha);
        SubscribeLocalEvent<TestScheduledBetaComponent, ScheduledUpdateEvent<TestScheduledBetaComponent>>(OnBeta);
    }

    private void OnAlpha(Entity<TestScheduledAlphaComponent> ent, ref ScheduledUpdateEvent<TestScheduledAlphaComponent> args)
    {
        AlphaFired.Add(ent);
        if (ent.Comp.RemainingRepeats > 0)
        {
            ent.Comp.RemainingRepeats--;
            _scheduler.Schedule<TestScheduledAlphaComponent>(ent, _timing.CurTime + ent.Comp.RepeatDelay, args.Meta);
        }
    }

    private void OnBeta(Entity<TestScheduledBetaComponent> ent, ref ScheduledUpdateEvent<TestScheduledBetaComponent> args)
    {
        BetaFired.Add(ent);
    }
}
