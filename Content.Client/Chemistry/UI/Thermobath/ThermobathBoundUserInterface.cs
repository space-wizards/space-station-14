using Content.Client.UserInterface.Controls;
using Content.Shared.Chemistry.Components;
using Content.Shared.Power.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Serialization;

namespace Content.Client.Chemistry.UI.Thermobath;

[UsedImplicitly]
public sealed partial class ThermobathBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ThermobathMenu? _window;

    /// <inheritdoc/>
    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ThermobathMenu>();
        _window.SetInfoFromEntity(EntMan, Owner);

        _window.OnPowerChanged += enabled => SendPredictedMessage(new PowerStateSetIsTurnedOnMessage(enabled));
        _window.OnSetpointChanged += setpoint => SendPredictedMessage(new ThermobathSetpointChangedMessage(setpoint));
        _window.OnModeChanged += mode => SendPredictedMessage(new ThermobathModeChangedMessage(mode));

        Update();
    }

    public override void Update()
    {
        if (_window == null)
            return;

        _window.Update(Owner);
    }
}

[Serializable, NetSerializable]
public enum ThermobathUiKey : byte
{
    Key
}
