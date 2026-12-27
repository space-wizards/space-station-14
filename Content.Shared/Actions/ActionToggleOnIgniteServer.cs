using Content.Shared.Actions.Components;
using Content.Shared.Atmos;

namespace Content.Shared.Actions;

/// <summary>
/// <see cref="ActionToggleOnIgniteComponent"/>
/// </summary>
public sealed partial class ActionToggleOnIgniteSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    [SubscribeLocalEvent]
    private void OnActionToggled(Entity<ActionToggleOnIgniteComponent> ent, ref ActionRelayedEvent<IgnitedEvent> args)
    {
        if (!TryComp<ActionComponent>(ent, out var action))
            return;

        if (action.Toggled == ent.Comp.Toggle)
            return;

        _actions.SetToggled((ent, action), ent.Comp.Toggle);

        if (ent.Comp.StartCooldown)
            _actions.StartUseDelay((ent, action));
    }
}
