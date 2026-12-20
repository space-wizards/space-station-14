using Content.Client.UserInterface.Systems.Actions;
using Content.Client.UserInterface.Systems.Admin;
using Content.Client.UserInterface.Systems.Bwoink;
using Content.Client.UserInterface.Systems.Character;
using Content.Client.UserInterface.Systems.Crafting;
using Content.Client.UserInterface.Systems.Emotes;
using Content.Client.UserInterface.Systems.EscapeMenu;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Client.UserInterface.Systems.Guidebook;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.Client.UserInterface.Systems.Sandbox;
using Content.Shared.Input;
using Robust.Client.Input;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Input;
using Robust.Shared.Player;

namespace Content.Client.UserInterface.Systems.MenuBar;

public sealed partial class GameTopMenuBarUIController : UIController
{
    [Dependency] private EscapeUIController _escape = default!;
    [Dependency] private AdminUIController _admin = default!;
    [Dependency] private CharacterUIController _character = default!;
    [Dependency] private CraftingUIController _crafting = default!;
    [Dependency] private AHelpUIController _ahelp = default!;
    [Dependency] private ActionUIController _action = default!;
    [Dependency] private SandboxUIController _sandbox = default!;
    [Dependency] private GuidebookUIController _guidebook = default!;
    [Dependency] private EmotesUIController _emotes = default!;
    private IInputManager _input = default!;

    private GameTopMenuBar? GameTopMenuBar => UIManager.GetActiveUIWidgetOrNull<GameTopMenuBar>();

    public override void Initialize()
    {
        base.Initialize();

        _input = IoCManager.Resolve<IInputManager>();

        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += LoadButtons;
        gameplayStateLoad.OnScreenUnload += UnloadButtons;
        _input.Contexts.ContextChanged += OnPlayerAttached;
    }

    public void UnloadButtons()
    {
        _escape.UnloadButton();
        _guidebook.UnloadButton();
        _admin.UnloadButton();
        _character.UnloadButton();
        _crafting.UnloadButton();
        _ahelp.UnloadButton();
        _action.UnloadButton();
        _sandbox.UnloadButton();
        _emotes.UnloadButton();
    }

    public void LoadButtons()
    {
        _escape.LoadButton();
        _guidebook.LoadButton();
        _admin.LoadButton();
        _character.LoadButton();
        _crafting.LoadButton();
        _ahelp.LoadButton();
        _action.LoadButton();
        _sandbox.LoadButton();
        _emotes.LoadButton();
    }

    private void OnPlayerAttached(object? _, ContextChangedEventArgs args)
    {
        if (GameTopMenuBar is null)
            return;

        var context = args.NewContext;

        if (context is null)
            return;

        GameTopMenuBar.EscapeButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.EscapeContext);
        GameTopMenuBar.GuidebookButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenGuidebook);
        GameTopMenuBar.AdminButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenAdminMenu);
        GameTopMenuBar.CharacterButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenCharacterMenu);
        GameTopMenuBar.CraftingButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenCraftingMenu);
        GameTopMenuBar.AHelpButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenAHelp);
        GameTopMenuBar.ActionButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenActionsMenu);
        GameTopMenuBar.SandboxButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenSandboxWindow);
        GameTopMenuBar.EmotesButton.Visible = context.FunctionExistsHierarchy(ContentKeyFunctions.OpenEmotesMenu);
        GameTopMenuBar.UpdateDraw();
    }
}
