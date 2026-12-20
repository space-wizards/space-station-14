using Content.Shared.Actions;
using Content.Shared.Rockhill;
using Robust.Shared.Player;

namespace Content.Server.Rockhill;

[RegisterComponent]
public sealed partial class RockhillHeldKeyComponent : Component
{
    public bool? Sprint;
}

public sealed class RockhillMovementHoldSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly RockhillSprintSystem _sprint = default!;
    [Dependency] private readonly RockhillSneakSystem _sneak = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<RockhillHoldMovementEvent>(OnRequest);
        SubscribeLocalEvent<RockhillHeldKeyComponent, PlayerDetachedEvent>(OnDetached);
    }

    private void OnRequest(RockhillHoldMovementEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is {} actor && GetNetEntity(actor) == msg.Actor)
            SetHeld(actor, msg.Sprint, msg.Pressed);
    }

    private void OnDetached(EntityUid uid, RockhillHeldKeyComponent comp, PlayerDetachedEvent args)
    {
        if (comp.Sprint is {} sprint)
            SetHeld(uid, sprint, false);
    }

    public void SetHeld(EntityUid uid, bool sprint, bool pressed)
    {
        if (!pressed)
        {
            if (!TryComp<RockhillHeldKeyComponent>(uid, out var held) || held.Sprint != sprint)
                return;

            held.Sprint = null;
            if (sprint)
                _sprint.Disable(uid);
            else
                _sneak.Disable(uid);
            return;
        }

        EntityUid? action;
        bool active;
        if (sprint && TryComp<RockhillSprintComponent>(uid, out var run))
            (action, active) = (run.Action, run.Active);
        else if (!sprint && TryComp<RockhillSneakComponent>(uid, out var sneak))
            (action, active) = (sneak.Action, sneak.Active);
        else
            return;

        if (action is not {} id)
            return;
        var tracker = EnsureComp<RockhillHeldKeyComponent>(uid);
        if (tracker.Sprint == sprint)
            return;

        // Route keydown through the same ownership, cooldown and action-blocker checks as the HUD.
        if (active || _actions.TryPerformInstantAction(uid, id))
            tracker.Sprint = sprint;
    }
}
