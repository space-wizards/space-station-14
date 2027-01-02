using Content.Shared.Silicons.RestorationConsole;
using Content.Shared.Silicons.StationAi;
using Robust.Client.UserInterface;

namespace Content.Client.Silicons.RestorationConsole;

public sealed class SiliconRestorationConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SiliconRestorationConsoleWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<SiliconRestorationConsoleWindow>();
        _window.SetOwner(Owner);

        _window.SendSiliconRestorationConsoleMessageAction += SendSiliconRestorationConsoleMessage;
        _window.OpenConfirmationDialogAction += OpenConfirmationDialog;
    }

    public override void Update()
    {
        base.Update();
        _window?.UpdateState();
    }

    private void OpenConfirmationDialog()
    {
        if (_window == null)
            return;

        _window.ConfirmationDialog?.Close();
        _window.ConfirmationDialog = new SiliconRestorationConsoleConfirmationDialog();
        _window.ConfirmationDialog.OpenCentered();
        _window.ConfirmationDialog.SendSiliconRestorationConsoleMessageAction += SendSiliconRestorationConsoleMessage;
    }

    private void SendSiliconRestorationConsoleMessage(SiliconRestorationConsoleAction action)
    {
        SendPredictedMessage(new SiliconRestorationConsoleMessage(action));
    }
}
