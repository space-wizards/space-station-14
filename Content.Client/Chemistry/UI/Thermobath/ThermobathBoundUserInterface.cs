using Content.Client.UserInterface.Controls;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Temperature.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Chemistry.UI.Thermobath;

[UsedImplicitly]
public sealed class ThermobathBoundUserInterface : BoundUserInterface
{
    private readonly ThermobathSystem _thermobathSystem;
    private readonly PowerStateSystem _powerState;

    [ViewVariables]
    private ThermobathMenu? _window;

    private ThermobathComponent? _thermobath;
    private ThermoregulatorComponent? _thermoregulator;

    public ThermobathBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _thermobathSystem = EntMan.System<ThermobathSystem>();
        _powerState = EntMan.System<PowerStateSystem>();
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ThermobathMenu>();
        _window.SetInfoFromEntity(EntMan, Owner);

        _window.OnPowerChanged += enabled => SendPredictedMessage(new PowerStateSetIsTurnedOnMessage(enabled));
        _window.OnSetpointChanged += setpoint => SendPredictedMessage(new ThermobathSetpointChangedMessage(setpoint));
        _window.OnModeChanged += mode => SendPredictedMessage(new ThermobathModeChangedMessage(mode));

        EntMan.TryGetComponent(Owner, out _thermobath);
        EntMan.TryGetComponent(Owner, out _thermoregulator);

        UpdateWindow();
    }

    public override void Update()
    {
        UpdateWindow();
    }

    private void UpdateWindow()
    {
        if (_window == null)
            return;

        _window.SetPowerSwitchState(_powerState.GetWorkingState(Owner));
        _window.SetPowered(_thermobathSystem.IsRunning(Owner));
        _window.SetBeakerPresent(_thermobathSystem.HasBeaker(Owner));
        _window.SetSolutionTemperature(_thermobathSystem.TryGetBeakerSolution(Owner, out var soln)
            ? soln.Value.Comp.Solution.Temperature
            : null);

        if (_thermobath == null || _thermoregulator == null)
            return;

        _window.SetMode(_thermobath.Mode);
        _window.SetCurrentTemperature(_thermoregulator.Temperature);
        _window.SetSetpoint(_thermobath.Setpoint);
        _window.SetActiveMode(_thermoregulator.ActiveMode);
    }
}
