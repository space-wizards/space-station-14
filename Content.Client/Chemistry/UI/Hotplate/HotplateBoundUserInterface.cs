using Content.Client.UserInterface.Controls;
using Content.Shared.Power.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Chemistry.UI.Hotplate;

[UsedImplicitly]
public sealed partial class HotplateBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private HotplateMenu? _window;

    /// <inheritdoc/>
    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<HotplateMenu>();
        _window.SetInfoFromEntity(EntMan, Owner);

        _window.OnPowerChanged += enabled => SendPredictedMessage(new PowerStateSetIsTurnedOnMessage(enabled));

        Update();
    }

    public override void Update()
    {
        if (_window == null)
            return;

        _window.Update(Owner);
    }
}
