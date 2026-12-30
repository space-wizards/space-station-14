using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Server.Mind;
using Content.Shared.Popups;
using Content.Shared.Silicons.RestorationConsole;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;

namespace Content.Server.Silicons.RestorationConsole;

public sealed partial class SiliconRestorationConsoleSystem : SharedSiliconRestorationConsoleSystem
{
    [Dependency] private readonly EuiManager _eui = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void FinalizeAction(Entity<Shared.Silicons.RestorationConsole.SiliconRestorationConsoleComponent> ent)
    {
        if (IsActionInProgress(ent) && ent.Comp.ActionTarget != null)
        {
            switch (ent.Comp.ActionType)
            {
                case SiliconRestorationConsoleAction.Repair:

                    // Send message to disembodied player that they are being revived
                    if (_mind.TryGetMind(ent.Comp.ActionTarget.Value, out _, out var mind) &&
                        mind.IsVisitingEntity &&
                        _player.TryGetSessionById(mind.UserId, out var session))
                    {
                        _eui.OpenEui(new ReturnToBodyEui(mind, _mind, _player), session);
                        _popup.PopupEntity(Loc.GetString("silicon-restoration-console-repair-finished"), ent);
                    }
                    else
                    {
                        _popup.PopupEntity(Loc.GetString("silicon-restoration-console-repair-successful"), ent);
                    }

                    // TODO: make predicted once a user is not required
                    if (ent.Comp.RepairFinishedSound != null)
                    {
                        _audio.PlayPvs(ent.Comp.RepairFinishedSound, ent);
                    }

                    break;

                case SiliconRestorationConsoleAction.Purge:

                    _popup.PopupEntity(Loc.GetString("silicon-restoration-console-purge-successful"), ent);

                    // TODO: make predicted once a user is not required
                    if (ent.Comp.PurgeFinishedSound != null)
                    {
                        _audio.PlayPvs(ent.Comp.PurgeFinishedSound, ent);
                    }

                    break;

                case SiliconRestorationConsoleAction.LawReset:
                    _popup.PopupEntity(Loc.GetString("silicon-restoration-console-law-reset-successful"), ent);

                    if (ent.Comp.LawResetFinishedSound != null)
                    {
                        _audio.PlayPvs(ent.Comp.LawResetFinishedSound, ent);
                    }

                    break;
            }
        }

        base.FinalizeAction(ent);
    }
}
