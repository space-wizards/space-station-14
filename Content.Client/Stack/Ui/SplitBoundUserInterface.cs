using Content.Client.Chemistry.UI;
using Content.Shared.Stacks;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Stack.Ui;

[UsedImplicitly]
public sealed class SplitStackBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables] private SplitWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SplitWindow>();

        if (EntMan.TryGetComponent<StackComponent>(Owner, out var comp))
            _window.SetBounds(comp.Count);

        _window.ApplyButton.OnPressed += _ =>
        {
            if (!int.TryParse(_window.AmountLineEdit.Text, out var i))
                return;

            SendPredictedMessage(new StackSplitMessage(i));
            _window.Close();
        };
    }
}
