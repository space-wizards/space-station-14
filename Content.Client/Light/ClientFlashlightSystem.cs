using System.Linq;
using Content.Client.Ghost;
using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Shared.Input;
using Content.Shared.Light;
using Content.Shared.Popups;
using Robust.Client.Player;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;

namespace Content.Client.Light;

/// <inheritdoc/>
public sealed partial class ClientFlashlightSystem : FlashlightSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private GhostSystem _ghost = default!;

    private SimpleRadialMenu? _menu;
    private readonly List<(EntityUid Uid, bool On)> _lights = new();
    private readonly List<(EntityUid Uid, bool On)> _displayed = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(_ => _menu?.Close());
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.ToggleFlashlight, new PointerInputCmdHandler(OnToggleFlashlightPressed, outsidePrediction: true))
            .Register<ClientFlashlightSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<ClientFlashlightSystem>();
        _menu?.Close();
        base.Shutdown();
    }

    private bool OnToggleFlashlightPressed(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (_player.LocalEntity is not { } player)
            return false;

        if (_menu != null)
        {
            _menu.Close();
            return true;
        }

        if (_ghost.IsGhost)
        {
            _ghost.ToggleGhostLight(player);
            return true;
        }

        CollectLights(player);
        switch (_lights.Count)
        {
            case 0:
                _popup.PopupCursor(Loc.GetString("flashlight-popup-no-flashlight"), player, PopupType.Medium);
                break;
            case 1:
                Toggle(_lights[0].Uid);
                break;
            default:
                _menu = new SimpleRadialMenu();
                _menu.OnClose += () => _menu = null;
                RefreshButtons(_menu);
                _menu.OpenOverMouseScreenPosition();
                break;
        }

        return true;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        if (_menu == null)
            return;

        if (_player.LocalEntity is not { } player || _ghost.IsGhost)
        {
            _menu.Close();
            return;
        }

        CollectLights(player);
        if (_lights.Count == 0)
            _menu.Close();
        else if (!_lights.SequenceEqual(_displayed))
            RefreshButtons(_menu);
    }

    private void CollectLights(EntityUid player)
    {
        _lights.Clear();
        foreach (var uid in EnumerateLights(player))
        {
            _lights.Add((uid, IsOn(uid)));
        }
    }

    private void RefreshButtons(SimpleRadialMenu menu)
    {
        _displayed.Clear();
        _displayed.AddRange(_lights);
        menu.SetButtons(GetButtons());
    }

    private IEnumerable<RadialMenuOptionBase> GetButtons()
    {
        foreach (var (uid, on) in _lights)
        {
            yield return new RadialMenuActionOption<EntityUid>(Toggle, uid)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(uid),
                ToolTip = Name(uid),
                IsSelected = on,
            };
        }
    }

    private void Toggle(EntityUid uid)
    {
        if (Exists(uid))
            RaisePredictiveEvent(new ToggleFlashlightEvent(GetNetEntity(uid)));
    }
}
