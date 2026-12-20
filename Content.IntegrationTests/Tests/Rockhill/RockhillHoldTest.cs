using Content.Server.Rockhill;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillHoldTest : GameTest
{
    [Test]
    [RunOnSide(Side.Server)]
    public void HoldReleaseIsIdempotentAndCannotReactivateExhaustedRunner()
    {
        var uid = SSpawn("MobHuman");
        var hold = SEntMan.System<RockhillMovementHoldSystem>();
        var sprint = SComp<RockhillSprintComponent>(uid);
        var sneak = SComp<RockhillSneakComponent>(uid);
        hold.SetHeld(uid, true, true);
        hold.SetHeld(uid, true, true);
        Assert.That(sprint.Active, Is.True);
        hold.SetHeld(uid, false, true);
        Assert.That(sprint.Active, Is.False);
        Assert.That(sneak.Active, Is.True);
        hold.SetHeld(uid, true, false);
        Assert.That(sneak.Active, Is.True);
        hold.SetHeld(uid, false, false);
        Assert.That(sneak.Active, Is.False);
        hold.SetHeld(uid, true, true);
        SEntMan.System<RockhillSprintSystem>().TrySpendStamina(uid, sprint.Current);
        hold.SetHeld(uid, true, false);
        hold.SetHeld(uid, true, false);
        Assert.That(sprint.Active, Is.False);
    }
}
