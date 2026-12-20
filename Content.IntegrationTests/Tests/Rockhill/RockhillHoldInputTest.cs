using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Rockhill;
using Content.Server.Rockhill;
using Robust.Client.Input;
using Robust.Shared.Configuration;
using Robust.Shared.Input;

namespace Content.IntegrationTests.Tests.Rockhill;

public sealed class RockhillHoldInputTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";
    [SidedDependency(Side.Client)] private IConfigurationManager _cfg = default!;

    [Test]
    public async Task AltAndShiftHoldThroughClientInputAndNetwork()
    {
        var alt = new KeyEventArgs(Keyboard.Key.Alt, false, true, false, false, false, 226);
        var shift = new KeyEventArgs(Keyboard.Key.Shift, false, true, false, true, false, 225);
        var oldEnabled = false;
        await Client.WaitPost(() =>
        {
            oldEnabled = InputManager.Enabled;
            InputManager.Enabled = true;
            _cfg.SetCVar(RockhillMovementCVars.HoldSprint, true);
            _cfg.SetCVar(RockhillMovementCVars.HoldSneak, true);
        });
        try
        {
            await Client.WaitPost(() => InputManager.KeyDown(alt));
            await RunTicks(6);
            await Server.WaitAssertion(() => Assert.That(SComp<RockhillSprintComponent>(SPlayer).Active, Is.True));
            await Client.WaitPost(() => InputManager.KeyDown(shift));
            await RunTicks(6);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SComp<RockhillSneakComponent>(SPlayer).Active, Is.True);
                Assert.That(SComp<RockhillSprintComponent>(SPlayer).Active, Is.False);
            });
            await Client.WaitPost(() => InputManager.KeyUp(shift));
            await RunTicks(6);
            await Server.WaitAssertion(() =>
            {
                Assert.That(SComp<RockhillSneakComponent>(SPlayer).Active, Is.False);
                Assert.That(SComp<RockhillSprintComponent>(SPlayer).Active, Is.True);
            });
            await Client.WaitPost(() => InputManager.KeyUp(alt));
            await RunTicks(6);
            await Server.WaitAssertion(() => Assert.That(SComp<RockhillSprintComponent>(SPlayer).Active, Is.False));
        }
        finally
        {
            await Client.WaitPost(() =>
            {
                InputManager.KeyUp(shift);
                InputManager.KeyUp(alt);
                InputManager.Enabled = oldEnabled;
                _cfg.SetCVar(RockhillMovementCVars.HoldSprint, false);
                _cfg.SetCVar(RockhillMovementCVars.HoldSneak, false);
            });
        }
    }
}
