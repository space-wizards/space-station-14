using Content.Client.Actions;
using Content.Shared.Rockhill;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;

namespace Content.Client.Rockhill;

public sealed partial class RockhillMovementInputSystem : EntitySystem
{
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;

    private const int LeftShift = 225;
    private const int LeftAlt = 226;
    private Keyboard.Key _eventKey;
    private (int Scan, bool Sprint)? _armedTap;
    private readonly bool[] _raw = new bool[2];
    private readonly bool[] _bound = new bool[2];
    private bool? _activeHold;
    private EntityUid? _heldActor;

    public override void Initialize()
    {
        _input.FirstChanceOnKeyEvent += ObserveModifier;
        _clyde.OnWindowFocused += OnWindowFocused;
        CommandBinds.Builder
            .Bind(RockhillMovementKeyFunctions.Sprint, InputCmdHandler.FromDelegate(_ => Rebound(true, true), _ => Rebound(true, false)))
            .Bind(RockhillMovementKeyFunctions.Sneak, InputCmdHandler.FromDelegate(_ => Rebound(false, true), _ => Rebound(false, false)))
            .Register<RockhillMovementInputSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<RockhillMovementInputSystem>();
        _input.FirstChanceOnKeyEvent -= ObserveModifier;
        _clyde.OnWindowFocused -= OnWindowFocused;
        base.Shutdown();
    }

    private bool HoldMode(bool sprint) => _cfg.GetCVar(sprint ? RockhillMovementCVars.HoldSprint : RockhillMovementCVars.HoldSneak);

    private static BoundKeyFunction Function(bool sprint) => sprint ? RockhillMovementKeyFunctions.Sprint : RockhillMovementKeyFunctions.Sneak;

    private bool HasBareBinding(bool sprint, Keyboard.Key key)
    {
        foreach (var binding in _input.GetKeyBindings(Function(sprint)))
        {
            if (binding.BaseKey == key && binding.Mod1 == Keyboard.Key.Unknown &&
                binding.Mod2 == Keyboard.Key.Unknown && binding.Mod3 == Keyboard.Key.Unknown)
                return true;
        }
        return false;
    }

    private void ObserveModifier(KeyEventArgs args, KeyEventType type)
    {
        _eventKey = args.Key;
        var left = (args.Key == Keyboard.Key.Alt && args.ScanCode == LeftAlt) ||
                   (args.Key == Keyboard.Key.Shift && args.ScanCode == LeftShift);
        bool? movement = !left ? null : HasBareBinding(true, args.Key) ? true : HasBareBinding(false, args.Key) ? false : null;
        if (type == KeyEventType.Down)
        {
            if (args.IsRepeat)
                return;

            var chord = _armedTap != null;
            _armedTap = null;
            if (movement is not {} sprint || _ui.KeyboardFocused != null || args.Control || args.System || args.AltGr)
                return;

            if (HoldMode(sprint))
                Held(sprint, true, true);
            else if (!chord && !(args.Key == Keyboard.Key.Alt ? args.Shift : args.Alt))
                _armedTap = (args.ScanCode, sprint);
        }
        else if (type == KeyEventType.Up)
        {
            if (movement is {} sprint)
                Held(sprint, false, true);
            if (_armedTap is {} tap && tap.Scan == args.ScanCode)
            {
                _armedTap = null;
                if (_ui.KeyboardFocused == null)
                    Trigger(tap.Sprint);
            }
        }
    }

    private void Rebound(bool sprint, bool pressed)
    {
        var i = sprint ? 1 : 0;
        // Raw modifier tracking survives movement/chord presses, which may release Robust key bindings.
        if (!pressed && _bound[i])
        {
            Held(sprint, false, false);
            return;
        }
        if (!pressed || _raw[i] || _armedTap != null || _ui.KeyboardFocused != null ||
            ((_eventKey is Keyboard.Key.Alt or Keyboard.Key.Shift) && HasBareBinding(sprint, _eventKey)))
            return;
        if (HoldMode(sprint))
            Held(sprint, true, false);
        else
            Trigger(sprint);
    }

    private void Held(bool sprint, bool pressed, bool raw)
    {
        var i = sprint ? 1 : 0;
        var source = raw ? _raw : _bound;
        if (source[i] == pressed)
            return;
        source[i] = pressed;
        if (pressed)
        {
            if (_activeHold != sprint)
            {
                if (_activeHold is {} previous)
                    SendHeld(previous, false);
                SendHeld(sprint, true);
            }
        }
        else if (!_raw[i] && !_bound[i] && _activeHold == sprint)
        {
            SendHeld(sprint, false);
            if (_raw[1 - i] || _bound[1 - i])
                SendHeld(!sprint, true);
        }
    }

    private void SendHeld(bool sprint, bool pressed)
    {
        var actor = pressed ? _player.LocalEntity : _heldActor;
        _activeHold = pressed ? sprint : null;
        _heldActor = pressed ? actor : null;
        if (actor is {} uid && _player.LocalEntity == uid)
            RaiseNetworkEvent(new RockhillHoldMovementEvent(GetNetEntity(uid), sprint, pressed));
    }

    private void Cancel()
    {
        _armedTap = null;
        Array.Clear(_raw);
        Array.Clear(_bound);
        if (_activeHold is {} mode)
            SendHeld(mode, false);
    }

    public override void Update(float frameTime)
    {
        if (_activeHold != null && (_ui.KeyboardFocused != null || _player.LocalEntity != _heldActor))
            Cancel();
    }

    private void OnWindowFocused(WindowFocusedEventArgs args)
    {
        if (!args.Focused)
            Cancel();
    }

    private void Trigger(bool sprint)
    {
        var id = sprint ? "ActionRockhillSprint" : "ActionRockhillSneak";
        foreach (var action in _actions.GetClientActions())
        {
            if (MetaData(action.Owner).EntityPrototype?.ID != id)
                continue;
            _actions.TriggerAction(action);
            return;
        }
    }
}
