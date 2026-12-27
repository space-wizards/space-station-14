using Content.Client.FeedbackPopup;
using Content.Client.Gameplay;
using Content.Client.Mapping;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Guidebook;
using Content.Client.UserInterface.Systems.Info;
using Content.Shared.CCVar;
using JetBrains.Annotations;
using Robust.Client.Console;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client.UserInterface.Systems.EscapeMenu;

[UsedImplicitly]
public sealed partial class EscapeUIController : UIController, IOnStateEntered<GameplayState>, IOnStateExited<GameplayState>, IOnStateChanged<MappingState>
{
    [Dependency] private IClientConsoleHost _console = default!;
    [Dependency] private IUriOpener _uri = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ChangelogUIController _changelog = default!;
    [Dependency] private InfoUIController _info = default!;
    [Dependency] private OptionsUIController _options = default!;
    [Dependency] private GuidebookUIController _guidebook = default!;
    [Dependency] private FeedbackPopupUIController _feedback = null!;
    [Dependency] private ILocalizationManager _loc = default!;

    private Options.UI.EscapeMenu? _escapeWindow;

    private MenuButton? EscapeButton => UIManager.GetActiveUIWidgetOrNull<MenuBar.Widgets.GameTopMenuBar>()?.EscapeButton;

    public void UnloadButton()
    {
        if (EscapeButton == null)
        {
            return;
        }

        EscapeButton.Pressed = false;
        EscapeButton.OnPressed -= EscapeButtonOnOnPressed;
    }

    public void LoadButton()
    {
        if (EscapeButton == null)
        {
            return;
        }

        EscapeButton.OnPressed += EscapeButtonOnOnPressed;
    }

    private void ActivateButton() => EscapeButton!.SetClickPressed(true);
    private void DeactivateButton() => EscapeButton!.SetClickPressed(false);

    public void HandleStateEntered()
    {
        DebugTools.Assert(_escapeWindow == null);

        _escapeWindow = UIManager.CreateWindow<Options.UI.EscapeMenu>();

        _escapeWindow.OnClose += () =>
        {
            if (EscapeButton != null)
            {
                DeactivateButton();
            }
        };

        _escapeWindow.OnOpen += () =>
        {
            if (EscapeButton != null)
            {
                ActivateButton();
            }
        };

        _escapeWindow.FeedbackButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _feedback.ToggleWindow();
        };

        _escapeWindow.ChangelogButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _changelog.ToggleWindow();
        };

        _escapeWindow.RulesButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _info.OpenWindow();
        };

        _escapeWindow.DisconnectButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _console.ExecuteCommand("disconnect");
        };

        _escapeWindow.OptionsButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _options.OpenWindow();
        };

        _escapeWindow.QuitButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _console.ExecuteCommand("quit");
        };

        _escapeWindow.AdminRemarksButton.OnPressed += _ =>
        {
            CloseEscapeWindow();
            _console.ExecuteCommand("adminremarks");
        };

        _escapeWindow.WikiButton.OnPressed += _ =>
        {
            _uri.OpenUri(_cfg.GetCVar(CCVars.InfoLinksWiki));
        };

        _escapeWindow.GuidebookButton.OnPressed += _ =>
        {
            _guidebook.ToggleGuidebook();
        };

        // Hide wiki button if we don't have a link for it.
        _escapeWindow.WikiButton.Visible = _cfg.GetCVar(CCVars.InfoLinksWiki) != "";

        _cfg.OnValueChanged(CCVars.SeeOwnNotes, OnSeeOwnNotesChanged, true);

        CommandBinds.Builder
            .Bind(EngineKeyFunctions.EscapeMenu,
                InputCmdHandler.FromDelegate(_ => ToggleWindow()))
            .Register<EscapeUIController>();
    }

    public void HandleStateExited()
    {
        _cfg.UnsubValueChanged(CCVars.SeeOwnNotes, OnSeeOwnNotesChanged);

        if (_escapeWindow != null)
        {
            _escapeWindow.Dispose();
            _escapeWindow = null;
        }

        CommandBinds.Unregister<EscapeUIController>();
    }

    public void OnStateEntered(GameplayState state)
    {
        HandleStateEntered();
    }

    public void OnStateExited(GameplayState state)
    {
        HandleStateExited();
    }

    public void OnStateEntered(MappingState state)
    {
        HandleStateEntered();
    }

    public void OnStateExited(MappingState state)
    {
        HandleStateExited();
    }

    private void OnSeeOwnNotesChanged(bool seeOwnNotes)
    {
        if (_escapeWindow == null)
            return;

        _escapeWindow.AdminRemarksButton.Disabled = !seeOwnNotes;
        _escapeWindow.AdminRemarksButton.ToolTip = !seeOwnNotes
            ? _loc.GetString("ui-escape-remarks-button-disabled")
            : null;
    }

    private void EscapeButtonOnOnPressed(ButtonEventArgs obj)
    {
        ToggleWindow();
    }

    private void CloseEscapeWindow()
    {
        _escapeWindow?.Close();
    }

    /// <summary>
    /// Toggles the game menu.
    /// </summary>
    public void ToggleWindow()
    {
        if (_escapeWindow == null)
            return;

        if (_escapeWindow.IsOpen)
        {
            CloseEscapeWindow();

            if (EscapeButton != null)
            {
                EscapeButton.Pressed = false;
            }
        }
        else
        {
            _escapeWindow.OpenCentered();
            if (EscapeButton != null)
            {
                EscapeButton.Pressed = true;
            }
        }
    }
}
