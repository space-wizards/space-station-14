using Content.Shared.Anomaly.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Anomaly.Ui;

/// <summary>
/// A BUI for the anomaly scanner, wraps an <see cref="AnomalyScannerMenu"/>.
/// </summary>
/// <seealso cref="AnomalyScannerComponent"/>
[UsedImplicitly]
public sealed class AnomalyScannerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private AnomalyScannerMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<AnomalyScannerMenu>();
        Update();
    }

    public override void Update()
    {
        base.Update();

        if (_menu != null && EntMan.TryGetComponent(Owner, out AnomalyScannerComponent? scanner))
            _menu.SetData(scanner.Data);
    }
}
