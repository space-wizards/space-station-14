using Content.Shared.Actions;
using Content.Shared.Atmos.Components;

namespace Content.Shared.Atmos.EntitySystems;

public abstract partial class SharedFirestarterSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actionsSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FirestarterComponent, MapInitEvent>(OnMapInit);
    }

    /// <summary>
    /// Adds the firestarter action.
    /// </summary>
    private void OnMapInit(EntityUid uid, FirestarterComponent component, MapInitEvent args)
    {
        _actionsSystem.AddAction(uid, ref component.FireStarterActionEntity, component.FireStarterAction, uid);
        Dirty(uid, component);
    }
}
