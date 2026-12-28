using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Power.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.Containers;

namespace Content.Client.Chemistry.EntitySystems;

/// <inheritdoc/>
public sealed partial class ClientThermobathSystem : ThermobathSystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<ThermobathComponent> _thermobathQuery;

    [SubscribeLocalEvent]
    private void OnThermoregulatorState(Entity<ThermoregulatorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_thermobathQuery.TryComp(ent, out var thermobath))
            UpdateUi((ent, thermobath));
    }

    [SubscribeLocalEvent]
    private void OnPowerState(Entity<PowerStateComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_thermobathQuery.TryComp(ent, out var thermobath))
            UpdateUi((ent, thermobath));
    }

    [SubscribeLocalEvent]
    private void OnThermobathState(Entity<ThermobathComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnSolutionChanged(Entity<SolutionComponent> ent, ref SolutionChangedEvent args)
    {
        var beaker = _solutionContainer.GetSolutionOwner(ent);
        if (_container.TryGetContainingContainer((beaker, null, null), out var container) &&
            container.ID == ThermobathComponent.BeakerSlotId &&
            _thermobathQuery.TryComp(container.Owner, out var thermobath))
        {
            UpdateUi((container.Owner, thermobath));
        }
    }

    protected override void UpdateUi(Entity<ThermobathComponent> ent)
    {
        if (_ui.TryGetOpenUi(ent.Owner, ThermobathUiKey.Key, out var bui))
            bui.Update();
    }
}
