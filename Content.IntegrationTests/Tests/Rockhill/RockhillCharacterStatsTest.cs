using System.Linq;
using Content.Server.Rockhill;
using Robust.Shared.Localization;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Rockhill;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillCharacterStatsTest : GameTest
{
    [SidedDependency(Side.Server)] private SharedVerbSystem _verbs = default!;

    [Test]
    [RunOnSide(Side.Server)]
    public void HumanHasSevenBaseAttributesAndPrivateVerb()
    {
        var human = SSpawn("MobHuman");
        var other = SSpawn("MobHuman");
        var stats = SComp<RockhillCharacterStatsComponent>(human);
        Assert.That(new[] { stats.Strength, stats.Perception, stats.Intelligence, stats.Constitution,
            stats.Endurance, stats.Speed, stats.Fortune }, Is.All.EqualTo(10));

        var own = _verbs.GetLocalVerbs(human, human, typeof(Verb)).Select(v => v.Text);
        var others = _verbs.GetLocalVerbs(human, other, typeof(Verb)).Select(v => v.Text);
        var label = Loc.GetString("rockhill-stats-verb");
        Assert.That(own, Does.Contain(label));
        Assert.That(others, Does.Not.Contain(label));
    }
    [Test]
    [RunOnSide(Side.Server)]
    public void HumanReceivesSprintAndEnduranceScalesWithCap()
    {
        var human = SSpawn("MobHuman");
        var sprint = SComp<RockhillSprintComponent>(human);
        Assert.That(sprint.Current, Is.EqualTo(100f));
        Assert.That(sprint.Action, Is.Not.Null);
        Assert.That(sprint.Energy, Is.EqualTo(1000f));
        Assert.That(RockhillSprintSystem.EnergyCapacity(10, 2), Is.EqualTo(1200f));
        Assert.That(RockhillSprintSystem.RecoveryMultiplier(0f, 1000f), Is.EqualTo(0.2f));
        Assert.That(RockhillSprintSystem.RecoveryMultiplier(1000f, 1000f), Is.EqualTo(1f));
        Assert.That(RockhillSprintSystem.RestRecoveryFraction(true, true),
            Is.GreaterThan(RockhillSprintSystem.RestRecoveryFraction(true, false)));
        Assert.That(RockhillSprintSystem.Capacity(20), Is.EqualTo(200f));
        Assert.That(RockhillSprintSystem.Capacity(25), Is.EqualTo(200f));
        Assert.That(RockhillSprintSystem.SpeedMultiplier(20) / RockhillSprintSystem.SpeedMultiplier(10),
            Is.EqualTo(1.05f).Within(0.0001f));
    }
    [Test]
    [RunOnSide(Side.Server)]
    public void SneakActionExistsAndNeverHidesInBrightLight()
    {
        var human = SSpawn("MobHuman");
        var sneak = SComp<RockhillSneakComponent>(human);
        Assert.That(sneak.Action, Is.Not.Null);
        Assert.That(sneak.Hidden, Is.False);
        var sprint = SComp<RockhillSprintComponent>(human);
        SEntMan.EventBus.RaiseLocalEvent(human, new RockhillSprintActionEvent());
        Assert.That(sprint.Active, Is.True);
        SEntMan.EventBus.RaiseLocalEvent(human, new RockhillSneakActionEvent());
        Assert.That(sneak.Active, Is.True);
        Assert.That(sprint.Active, Is.False);
        Assert.That(sneak.Hidden, Is.False);
        SEntMan.EventBus.RaiseLocalEvent(human, new RockhillSprintActionEvent());
        Assert.That(sneak.Active, Is.False);
        Assert.That(sprint.Active, Is.True);
        Assert.That(RockhillSneakSystem.ShouldHide(0.05f, 0, false), Is.True);
        Assert.That(RockhillSneakSystem.ShouldHide(0.2f, 0, false), Is.False);
        Assert.That(RockhillSneakSystem.ShouldHide(0.2f, 3, false), Is.True);
        Assert.That(RockhillSneakSystem.ShouldHide(0.8f, 10, true), Is.False);
    }
    [Test]
    [RunOnSide(Side.Server)]
    public void SprintBillsBothPoolsOnceAndRestRegeneratesEnergy()
    {
        var human = SSpawn("MobHuman");
        var sprint = SComp<RockhillSprintComponent>(human);
        var system = SEntMan.System<RockhillSprintSystem>();
        SEntMan.EventBus.RaiseLocalEvent(human, new RockhillSprintActionEvent());
        system.AdvanceResources(human, sprint, 0.2f, 1f);
        Assert.That(sprint.Current, Is.EqualTo(98f));
        Assert.That(sprint.Energy, Is.EqualTo(998f));
        Assert.That(sprint.Active, Is.True);

        system.AdvanceResources(human, sprint, sprint.RecoveryDelay + 1f, 0f);
        Assert.That(sprint.Current, Is.EqualTo(100f));
        Assert.That(sprint.Energy, Is.EqualTo(998f));

        system.AdvanceResources(human, sprint, 0.2f, 50f);
        Assert.That(sprint.Current, Is.Zero);
        Assert.That(sprint.Energy, Is.EqualTo(898f));
        Assert.That(sprint.Active, Is.False);

        system.AdvanceResources(human, sprint, 1f, 0f, resting: true);
        Assert.That(sprint.Energy, Is.GreaterThan(898f));
        Assert.That(sprint.Current, Is.Zero);
    }

}
