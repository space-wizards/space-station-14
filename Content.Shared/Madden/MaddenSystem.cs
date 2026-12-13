using Content.Shared.Administration.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Administration.Managers;
using Content.Shared.Antag;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared.Madden;

/// <summary>
/// This handles items that give the Maddened antag status such as Thronglers, giving the status when picked up and lost when dropped.
/// </summary>
public sealed partial class MaddenSystem : EntitySystem
{
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private ISharedAdminManager _admin = default!;
    [Dependency] private SharedChatSystem _chatSystem = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    private readonly TimeSpan _announcementCooldownPerItem = new(0, 3, 0);

    #region Subscriptions

    [SubscribeLocalEvent]
    private void OnParentChange(Entity<MaddeningComponent> ent, ref EntParentChangedMessage args)
    {
        HandleMaddeningItemMove(ent);
    }

    [SubscribeLocalEvent]
    private void OnComponentRemove(Entity<MaddeningComponent> ent, ref ComponentRemove args)
    {
        Unmadden(ent.Comp.MaddenedEntity);
        ent.Comp.MaddenedEntity = null;
    }

    [SubscribeLocalEvent]
    private void OnBriefing(Entity<MaddenedRoleComponent> ent, ref GetBriefingEvent args)
    {
        args.Append(Loc.GetString("maddened-role-greeting"));
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<MaddeningComponent> ent, ref MapInitEvent args)
    {
        var containers = _container.GetContainingContainers((ent, Transform(ent.Owner)));

        foreach (var container in containers)
        {
            if (_mind.TryGetMind(container.Owner, out var mind, out _))
            {
                Enmadden(container.Owner, ent);
                break;
            }
        }
    }

    #endregion

    private void HandleMaddeningItemMove(Entity<MaddeningComponent> ent)
    {
        var newVictim = EntityUid.Invalid;

        var getActing = GetActingParent(ent);

        if (getActing is not null && _mind.TryGetMind(getActing.Value, out _, out _))
            newVictim = getActing.Value;

        if (newVictim != ent.Comp.MaddenedEntity)
        {
            Unmadden(ent.Comp.MaddenedEntity);
            ent.Comp.MaddenedEntity = null;
            Dirty(ent);
            Enmadden(newVictim, ent);
        }
    }

    public EntityUid? GetActingParent(EntityUid? ent)
    {
        if (ent is null || !Exists(ent.Value))
            return null;

        var xform = Transform(ent.Value);
        var parent = xform.ParentUid;

        if (HasComp<MapGridComponent>(parent) || HasComp<MapComponent>(parent))
            return ent;

        if (HasComp<ActorComponent>(parent))
            return parent;

        return GetActingParent(parent);
    }

    public void Enmadden(EntityUid victim, Entity<MaddeningComponent> maddeningEnt)
    {
        var comp = maddeningEnt.Comp;
        Enmadden(victim, comp.Stinger, comp.AnnouncementText, comp.AnnouncementSender, maddeningEnt);
    }

    public void Enmadden(EntityUid victim,
        SoundSpecifier? stinger,
        string? announcementText,
        string? announcementSender,
        Entity<MaddeningComponent>? maddeningEnt)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (!_mind.TryGetMind(victim, out var victimMind, out _) || !TryComp<ActorComponent>(victim, out var actor))
            return;

        if (_admin.IsAdmin(actor.PlayerSession))
            return;

        EnsureComp<MaddenedComponent>(victim, out var maddenedComp);
        if (maddenedComp.IsMaddened)
        {
            if (maddeningEnt is not null)
            {
                maddeningEnt.Value.Comp.MaddenedEntity = victim;
                Dirty(maddeningEnt.Value);
            }
            maddenedComp.LastMaddened = _gameTiming.CurTime;
            Dirty<MaddenedComponent>((victim, maddenedComp));
            return;
        }

        maddenedComp.IsMaddened = true;

        var previousMaddenedTime = maddenedComp.LastMaddened;
        maddenedComp.LastMaddened = _gameTiming.CurTime;

        EnsureComp<KillSignComponent>(victim);

        Dirty<MaddenedComponent>((victim, maddenedComp));

        _role.MindAddRole(victimMind, "MindRoleMaddened");
        _antag.SendBriefing(victim, Loc.GetString("maddened-role-greeting"), Color.Silver, previousMaddenedTime is null ? stinger : null);
        _adminLog.Add(
            LogType.AntagSelection,
            LogImpact.Extreme,
            $"{ToPrettyString(victim):player} was maddened by {ToPrettyString(maddeningEnt):entity}.");

        if (maddeningEnt is not null)
        {
            maddeningEnt.Value.Comp.MaddenedEntity = victim;
            Dirty(maddeningEnt.Value);
        }

        if (announcementText is null || announcementSender is null)
            return;

        if (previousMaddenedTime != null &&
            _gameTiming.CurTime < previousMaddenedTime + _announcementCooldownPerItem)
            return;

        _chatSystem.DispatchGlobalAnnouncement(Loc.GetString(announcementText),
            Loc.GetString(announcementSender),
            announcementSound: stinger,
            colorOverride: Color.DarkGray);
    }

    public void Unmadden(EntityUid? maddenedEnt)
    {
        if (_gameTiming.ApplyingState)
            return;

        if (maddenedEnt is null || !_mind.TryGetMind(maddenedEnt.Value, out var mind, out _))
            return;

        RemCompDeferred<KillSignComponent>(maddenedEnt.Value);

        if (TryComp<MaddenedComponent>(maddenedEnt.Value, out var maddened))
        {
            maddened.IsMaddened = false;
            maddened.LastMaddened = _gameTiming.CurTime;
            Dirty<MaddenedComponent>((maddenedEnt.Value, maddened));
        }

        if(_role.MindHasRole<MaddenedRoleComponent>(mind))
            _role.MindRemoveRole(mind, "MindRoleMaddened");
        _adminLog.Add(LogType.AntagSelection,
            LogImpact.High,
            $"{ToPrettyString(maddenedEnt.Value):player} lost their maddened status.");
    }
}
