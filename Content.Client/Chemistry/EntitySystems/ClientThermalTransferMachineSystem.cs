using Content.Client.Chemistry.UI.Hotplate;
using Content.Client.Chemistry.UI.Thermobath;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Power.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.Containers;

namespace Content.Client.Chemistry.EntitySystems;

/// <inheritdoc/>
public sealed partial class ClientThermalTransferMachineSystem : ThermalTransferMachineSystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    /// <summary> Updates UI of device if it is open. </summary>
    [SubscribeLocalEvent]
    private void OnThermoregulatorState(Entity<ThermoregulatorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        TryUpdateUi(ent);
    }

    /// <summary> Updates UI of device if it is open. </summary>
    [SubscribeLocalEvent]
    private void OnPowerState(Entity<PowerStateComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        TryUpdateUi(ent);
    }

    /// <summary> Updates UI of device if it is open. </summary>
    [SubscribeLocalEvent]
    private void OnThermobathState(Entity<ThermalTransferMachineComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateUi(ent);
    }

    /// <summary> Updates UI of device if it is open and beaker is inside. </summary>
    [SubscribeLocalEvent]
    private void OnSolutionChanged(Entity<SolutionComponent> ent, ref SolutionChangedEvent args)
    {
        var beaker = _solutionContainer.GetSolutionOwner(ent);
        if (_container.TryGetContainingContainer((beaker, null, null), out var container) &&
            container.ID == ThermalTransferMachineComponent.BeakerSlotId)
        {
            TryUpdateUi(container.Owner);
        }
    }

    /// <inheritdoc/>
    protected override void UpdateUi(Entity<ThermalTransferMachineComponent> ent)
    {
        if (_ui.TryGetOpenUi(ent.Owner, ThermobathUiKey.Key, out var thermobathBui))
            thermobathBui.Update();

        if (_ui.TryGetOpenUi(ent.Owner, HotplateUiKey.Key, out var hotplateBui))
            hotplateBui.Update();
    }

    private void TryUpdateUi(EntityUid uid)
    {
        if (ThermobathQuery.TryComp(uid, out var thermobath))
            UpdateUi((uid, thermobath));
    }
}
