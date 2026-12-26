using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Cargo.Components;
using Content.Server.NameIdentifier;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.NameIdentifier;
using Content.Shared.Paper;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Server.Containers;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private NameIdentifierSystem _nameIdentifier = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSys = default!;
    [Dependency] private EntityRelationsSystem _relations = default!;

    [Dependency] private EntityQuery<StackComponent> _stackQuery = default!;
    [Dependency] private EntityQuery<ContainerManagerComponent> _containerManagerQuery = default!;
    [Dependency] private EntityQuery<CargoBountyLabelComponent> _cargoBountyLabelQuery = default!;

    private static readonly ProtoId<NameIdentifierGroupPrototype> BountyNameIdentifierGroup = "Bounty";

    private void InitializeBounty()
    {
        SubscribeLocalEvent<CargoBountyConsoleComponent, BoundUIOpenedEvent>(OnBountyConsoleOpened);
        SubscribeLocalEvent<CargoBountyConsoleComponent, BountyPrintLabelMessage>(OnPrintLabelMessage);
        SubscribeLocalEvent<CargoBountyConsoleComponent, BountySkipMessage>(OnSkipBountyMessage);
        SubscribeLocalEvent<CargoBountyConsoleComponent, BountyClaimedMessage>(OnBountyClaimedMessage);
        SubscribeLocalEvent<CargoBountyConsoleComponent, BountySetStatusMessage>(OnSetBountyStatusMessage);
        SubscribeLocalEvent<CargoBountyLabelComponent, PriceCalculationEvent>(OnGetBountyPrice);
        SubscribeLocalEvent<EntitySoldEvent>(OnSold);
        SubscribeLocalEvent<StationCargoBountyDatabaseComponent, MapInitEvent>(OnMapInit);
    }

    private void OnBountyConsoleOpened(EntityUid uid, CargoBountyConsoleComponent component, BoundUIOpenedEvent args)
    {
        UpdateBountyConsole((uid, null));
    }

    private void OnPrintLabelMessage(EntityUid uid, CargoBountyConsoleComponent component, BountyPrintLabelMessage args)
    {
        if (Timing.CurTime < component.NextPrintTime)
            return;

        if (_station.GetOwningStation(uid) is not { } station)
            return;

        if (!TryGetBountyFromId(station, args.BountyId, out var bounty))
            return;

        var label = SpawnAtPosition(component.BountyLabelId, Transform(uid).Coordinates);
        component.NextPrintTime = Timing.CurTime + component.PrintDelay;
        SetupBountyLabel(label, station, bounty.Value);
        _audio.PlayPvs(component.PrintSound, uid);

        UpdateBountyConsoles();
    }

    private void OnSkipBountyMessage(EntityUid uid, CargoBountyConsoleComponent component, BountySkipMessage args)
    {
        if (_station.GetOwningStation(uid) is not { } station || !TryComp<StationCargoBountyDatabaseComponent>(station, out var bountyDbComp))
            return;

        if (Timing.CurTime < bountyDbComp.NextSkipTime)
            return;

        if (args.Actor is not { Valid: true } mob)
            return;

        if (!_accessReaderSystem.IsAllowed(mob, uid))
        {
            PlayDenySound((uid, component));
            return;
        }

        if (!TryRemoveBounty(station, args.BountyId, true, args.Actor))
            return;

        bountyDbComp.NextSkipTime = Timing.CurTime + bountyDbComp.SkipDelay;
        FillBountyDatabase(station);
        _audio.PlayPvs(component.SkipSound, uid);
    }

    private void OnSetBountyStatusMessage(Entity<CargoBountyConsoleComponent> ent, ref BountySetStatusMessage args)
    {
        if (args.Actor is not { Valid: true } actor)
            return;

        if (_station.GetOwningStation(ent.Owner) is not { } station
            || !TryComp<StationCargoBountyDatabaseComponent>(station, out var bountyDbComp))
            return;

        if (Timing.CurTime < bountyDbComp.NextStatusUpdateTime)
            return;

        if (!TryGetBountyIndexFromId(station, args.BountyId, out var index, bountyDbComp))
            return;

        if (bountyDbComp.Statuses.Count == 0 || args.Status < 0 || bountyDbComp.Statuses.Count <= args.Status)
            return;

        var bounty = bountyDbComp.Bounties[index];
        var status = bountyDbComp.Statuses[args.Status];
        bountyDbComp.Bounties[index] = bounty with { Status = status };

        bountyDbComp.NextStatusUpdateTime = Timing.CurTime + bountyDbComp.StatusUpdateDelay;

        UpdateBountyConsoles();
    }

    private void OnBountyClaimedMessage(Entity<CargoBountyConsoleComponent> ent, ref BountyClaimedMessage args)
    {
        if (args.Actor is not { Valid: true } actor)
            return;

        if (_station.GetOwningStation(ent.Owner) is not { } station
            || !TryComp<StationCargoBountyDatabaseComponent>(station, out var bountyDbComp))
            return;

        if (Timing.CurTime < bountyDbComp.NextClaimTime)
            return;

        if (!TryGetBountyIndexFromId(station, args.BountyId, out var index, bountyDbComp))
            return;

        if (_identity.GetIdentityShortInfo(actor, ent.Owner) is not { } name)
        {
            PlayDenySound(ent);
            return;
        }

        var netEnt = GetNetEntity(actor);
        var bounty = bountyDbComp.Bounties[index];

        // Click same claimant to unclaim, otherwise replace current claimant.
        var claimants = new List<KeyValuePair<NetEntity, string>>(bounty.Claimants);
        SoundSpecifier? sound = null;
        switch (claimants.FindIndex(e => e.Key == netEnt), claimants.Count)
        {
            case var (idx, _) when idx >= 0:
                sound = ent.Comp.ClaimRemoveSound;
                claimants.RemoveAt(idx);
                break;
            case (-1, var count) when count >= bountyDbComp.MaxClaimants:
                sound = ent.Comp.ClaimAddRemoveSound;
                claimants.RemoveAt(0);
                claimants.Add(new(netEnt, name));
                break;
            case (-1, _):
                sound = ent.Comp.ClaimAddSound;
                claimants.Add(new(netEnt, name));
                break;
        }
        bountyDbComp.Bounties[index] = bounty with { Claimants = claimants };
        bountyDbComp.NextClaimTime = Timing.CurTime + bountyDbComp.ClaimDelay;

        _audio.PlayPvs(sound, ent.Owner);

        UpdateBountyConsoles();
    }

    public void SetupBountyLabel(EntityUid uid, EntityUid stationId, CargoBountyData bounty, PaperComponent? paper = null, CargoBountyLabelComponent? label = null)
    {
        if (!Resolve(uid, ref paper, ref label) || !ProtoMan.Resolve<CargoBountyPrototype>(bounty.Bounty, out var prototype))
            return;

        label.Id = bounty.Id;
        _relations.SetRelation(uid, ref label.AssociatedStationId, stationId);
        var msg = new FormattedMessage();
        msg.AddMarkupOrThrow(Loc.GetString("bounty-manifest-header", ("id", bounty.Id)));
        msg.PushNewline();
        msg.AddMarkupOrThrow(Loc.GetString("bounty-manifest-list-start"));
        msg.PushNewline();
        foreach (var entry in prototype.Entries)
        {
            msg.AddMarkupOrThrow($"- {Loc.GetString("bounty-console-manifest-entry",
                ("amount", entry.Amount),
                ("item", Loc.GetString(entry.Name)))}");
            msg.PushNewline();
        }
        msg.AddMarkupOrThrow(Loc.GetString("bounty-console-manifest-reward", ("reward", prototype.Reward)));
        _paperSystem.SetContent((uid, paper), msg.ToMarkup());
    }

    /// <summary>
    /// Bounties do not sell for any currency. The reward for a bounty is
    /// calculated after it is sold separately from the selling system.
    /// </summary>
    private void OnGetBountyPrice(EntityUid uid, CargoBountyLabelComponent component, ref PriceCalculationEvent args)
    {
        if (args.Handled || component.Calculating)
            return;

        // make sure this label was actually applied to a crate.
        if (!_container.TryGetContainingContainer((uid, null, null), out var container) || container.ID != LabelSystem.ContainerName)
            return;

        if (component.AssociatedStationId is not { } station || !TryComp<StationCargoBountyDatabaseComponent>(station, out var database))
            return;

        if (database.CheckedBounties.Contains(component.Id))
            return;

        if (!TryGetBountyFromId(station, component.Id, out var bounty, database))
            return;

        if (!ProtoMan.Resolve(bounty.Value.Bounty, out var bountyPrototype) ||
            !IsBountyComplete(container.Owner, bountyPrototype))
            return;

        database.CheckedBounties.Add(component.Id);
        args.Handled = true;

        component.Calculating = true;
        args.Price = bountyPrototype.Reward - _pricing.GetPrice(container.Owner, pricingStack: args.PricingStack);
        component.Calculating = false;
    }

    private void OnSold(ref EntitySoldEvent args)
    {
        foreach (var sold in args.Sold)
        {
            if (!TryGetBountyLabel(sold, out _, out var component))
                continue;

            if (component.AssociatedStationId is not { } station || !TryGetBountyFromId(station, component.Id, out var bounty))
            {
                continue;
            }

            if (!IsBountyComplete(sold, bounty.Value))
            {
                continue;
            }

            TryRemoveBounty(station, bounty.Value.Id, false);
            FillBountyDatabase(station);
            _adminLogger.Add(LogType.Action, LogImpact.Low, $"Bounty \"{bounty.Value.Bounty}\" (id:{bounty.Value.Id}) was fulfilled");
        }
    }

    private bool TryGetBountyLabel(EntityUid uid,
        [NotNullWhen(true)] out EntityUid? labelEnt,
        [NotNullWhen(true)] out CargoBountyLabelComponent? labelComp)
    {
        labelEnt = null;
        labelComp = null;
        if (!_containerManagerQuery.TryGetComponent(uid, out var containerMan))
            return false;

        // make sure this label was actually applied to a crate.
        if (!_container.TryGetContainer(uid, LabelSystem.ContainerName, out var container, containerMan))
            return false;

        if (container.ContainedEntities.FirstOrNull() is not { } label ||
            !_cargoBountyLabelQuery.TryGetComponent(label, out var component))
            return false;

        labelEnt = label;
        labelComp = component;
        return true;
    }

    private void OnMapInit(EntityUid uid, StationCargoBountyDatabaseComponent component, MapInitEvent args)
    {
        FillBountyDatabase(uid, component);
    }

    /// <summary>
    /// Fills up the bounty database with random bounties.
    /// </summary>
    public void FillBountyDatabase(EntityUid uid, StationCargoBountyDatabaseComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        while (component.Bounties.Count < component.MaxBounties)
        {
            if (!TryAddBounty(uid, component))
                break;
        }

        UpdateBountyConsoles();
    }

    public void RerollBountyDatabase(Entity<StationCargoBountyDatabaseComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return;

        entity.Comp.Bounties.Clear();
        FillBountyDatabase(entity);
    }

    public bool IsBountyComplete(EntityUid container, out HashSet<EntityUid> bountyEntities)
    {
        if (!TryGetBountyLabel(container, out _, out var component))
        {
            bountyEntities = new();
            return false;
        }

        var station = component.AssociatedStationId;
        if (station == null)
        {
            bountyEntities = new();
            return false;
        }

        if (!TryGetBountyFromId(station.Value, component.Id, out var bounty))
        {
            bountyEntities = new();
            return false;
        }

        return IsBountyComplete(container, bounty.Value, out bountyEntities);
    }

    public bool IsBountyComplete(EntityUid container, CargoBountyData data)
    {
        return IsBountyComplete(container, data, out _);
    }

    public bool IsBountyComplete(EntityUid container, CargoBountyData data, out HashSet<EntityUid> bountyEntities)
    {
        if (!ProtoMan.Resolve(data.Bounty, out var proto))
        {
            bountyEntities = new();
            return false;
        }

        return IsBountyComplete(container, proto.Entries, out bountyEntities);
    }

    public bool IsBountyComplete(EntityUid container, string id)
    {
        if (!ProtoMan.TryIndex<CargoBountyPrototype>(id, out var proto))
            return false;

        return IsBountyComplete(container, proto.Entries);
    }

    public bool IsBountyComplete(EntityUid container, ProtoId<CargoBountyPrototype> prototypeId)
    {
        var prototype = ProtoMan.Index(prototypeId);

        return IsBountyComplete(container, prototype.Entries);
    }

    public bool IsBountyComplete(EntityUid container, CargoBountyPrototype prototype)
    {
        return IsBountyComplete(container, prototype.Entries);
    }

    public bool IsBountyComplete(EntityUid container, IEnumerable<CargoBountyItemEntry> entries)
    {
        return IsBountyComplete(container, entries, out _);
    }

    public bool IsBountyComplete(EntityUid container, IEnumerable<CargoBountyItemEntry> entries, out HashSet<EntityUid> bountyEntities)
    {
        return IsBountyComplete(GetBountyEntities(container), entries, out bountyEntities);
    }

    /// <summary>
    /// Determines whether the <paramref name="entity"/> meets the criteria for the bounty <paramref name="entry"/>.
    /// </summary>
    /// <returns>true if <paramref name="entity"/> is a valid item for the bounty entry, otherwise false</returns>
    public bool IsValidBountyEntry(EntityUid entity, CargoBountyItemEntry entry)
    {
        if (!_whitelistSys.IsValid(entry.Whitelist, entity))
            return false;

        if (entry.Blacklist != null && _whitelistSys.IsValid(entry.Blacklist, entity))
            return false;

        return true;
    }

    public bool IsBountyComplete(HashSet<EntityUid> entities, IEnumerable<CargoBountyItemEntry> entries, out HashSet<EntityUid> bountyEntities)
    {
        bountyEntities = new();

        foreach (var entry in entries)
        {
            var count = 0;

            // store entities that already satisfied an
            // entry so we don't double-count them.
            var temp = new HashSet<EntityUid>();
            foreach (var entity in entities)
            {
                if (!IsValidBountyEntry(entity, entry))
                    continue;

                count += _stackQuery.CompOrNull(entity)?.Count ?? 1;
                temp.Add(entity);

                if (count >= entry.Amount)
                    break;
            }

            if (count < entry.Amount)
                return false;

            foreach (var ent in temp)
            {
                entities.Remove(ent);
                bountyEntities.Add(ent);
            }
        }

        return true;
    }

    private HashSet<EntityUid> GetBountyEntities(EntityUid uid)
    {
        var entities = new HashSet<EntityUid>
        {
            uid
        };
        if (!TryComp<ContainerManagerComponent>(uid, out var containers))
            return entities;

        foreach (var container in containers.Containers.Values)
        {
            foreach (var ent in container.ContainedEntities)
            {
                if (_cargoBountyLabelQuery.HasComponent(ent))
                    continue;

                var children = GetBountyEntities(ent);
                foreach (var child in children)
                {
                    entities.Add(child);
                }
            }
        }

        return entities;
    }

    [PublicAPI]
    public bool TryAddBounty(EntityUid uid, StationCargoBountyDatabaseComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return false;

        // todo: consider making the cargo bounties weighted.
        var allBounties = ProtoMan.EnumeratePrototypes<CargoBountyPrototype>()
            .Where(p => p.Group == component.Group)
            .ToList();
        var filteredBounties = new List<CargoBountyPrototype>();
        foreach (var proto in allBounties)
        {
            if (component.Bounties.Any(b => b.Bounty == proto.ID))
                continue;
            filteredBounties.Add(proto);
        }

        var pool = filteredBounties.Count == 0 ? allBounties : filteredBounties;
        var bounty = _random.Pick(pool);
        return TryAddBounty(uid, bounty, component);
    }

    [PublicAPI]
    public bool TryAddBounty(EntityUid uid, string bountyId, StationCargoBountyDatabaseComponent? component = null)
    {
        if (!ProtoMan.TryIndex<CargoBountyPrototype>(bountyId, out var bounty))
        {
            return false;
        }

        return TryAddBounty(uid, bounty, component);
    }

    public bool TryAddBounty(EntityUid uid, CargoBountyPrototype bounty, StationCargoBountyDatabaseComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return false;

        if (component.Bounties.Count >= component.MaxBounties)
            return false;

        _nameIdentifier.GenerateUniqueNameModifier(BountyNameIdentifierGroup, out var randomVal);

        var defaultStatus = string.Empty;
        if (component.Statuses.Count > 0)
            defaultStatus = component.Statuses[0];

        var newBounty = new CargoBountyData(bounty, defaultStatus, randomVal);
        // This bounty id already exists! Probably because NameIdentifierSystem ran out of ids.
        if (component.Bounties.Any(b => b.Id == newBounty.Id))
        {
            Log.Error("Failed to add bounty {ID} because another one with the same ID already existed!", newBounty.Id);
            return false;
        }
        component.Bounties.Add(newBounty);
        _adminLogger.Add(LogType.Action, LogImpact.Low, $"Added bounty \"{bounty.ID}\" (id:{component.TotalBounties}) to station {ToPrettyString(uid)}");
        component.TotalBounties++;
        return true;
    }

    /// <summary>
    /// Tries to remove a bounty from the bounty list and add to the history
    /// </summary>
    /// <param name="ent"> Station entity and BountyDatabaseComponent</param>
    /// <param name="bountyId"> Id of the removed bounty </param>
    /// <param name="skipped"> Whether the bounty was skipped or completed </param>
    /// <param name="actor"> EntityUid of the player who skipped the bounty </param>
    /// <returns>True if the bounty was removed, otherwise false</returns>
    [PublicAPI]
    public bool TryRemoveBounty(
        Entity<StationCargoBountyDatabaseComponent?> ent,
        string bountyId,
        bool skipped,
        EntityUid? actor = null
    )
    {
        if (!Resolve(ent, ref ent.Comp))
            return false;

        if (!TryGetBountyIndexFromId(ent, bountyId, out var index, ent.Comp))
            return false;

        string? actorName = null;
        if (actor != null)
            actorName = _identity.GetIdentityShortInfo(actor.Value, ent.Owner);

        ent.Comp.History.Add(
            new CargoBountyHistoryData(
                ent.Comp.Bounties[index],
                skipped ? CargoBountyHistoryData.BountyResult.Skipped : CargoBountyHistoryData.BountyResult.Completed,
                Timing.CurTime,
                actorName
            )
        );
        ent.Comp.Bounties.RemoveAt(index);
        return true;
    }

    // Index is -1 when false
    public bool TryGetBountyIndexFromId(
        EntityUid uid,
        string id,
        out int index,
        StationCargoBountyDatabaseComponent? component = null
    )
    {
        index = -1;
        if (!Resolve(uid, ref component))
            return false;

        index = component.Bounties.FindIndex(b => b.Id == id);
        return index >= 0;
    }

    public bool TryGetBountyFromId(
        EntityUid uid,
        string id,
        [NotNullWhen(true)] out CargoBountyData? bounty,
        StationCargoBountyDatabaseComponent? component = null)
    {
        bounty = null;
        if (!Resolve(uid, ref component))
            return false;

        if (!TryGetBountyIndexFromId(uid, id, out var index, component))
            return false;

        bounty = component.Bounties[index];
        return true;
    }

    public void UpdateBountyConsoles()
    {
        var query = EntityQueryEnumerator<CargoBountyConsoleComponent, UserInterfaceComponent>();
        while (query.MoveNext(out var uid, out _, out var ui))
        {
            UpdateBountyConsole((uid, ui));
        }
    }

    private void UpdateBountyConsole(Entity<UserInterfaceComponent?> ent)
    {
        if (_station.GetOwningStation(ent.Owner) is not { } station
            || !TryComp<StationCargoBountyDatabaseComponent>(station, out var bountyDbComp))
            return;

        var untilNextSkip = bountyDbComp.NextSkipTime - Timing.CurTime;
        var nextPrintTime = TimeSpan.Zero;
        if (TryComp<CargoBountyConsoleComponent>(ent, out var printing))
            nextPrintTime = printing.NextPrintTime - Timing.CurTime;

        _uiSystem.SetUiState(ent, CargoConsoleUiKey.Bounty, new CargoBountyConsoleState(bountyDbComp.Bounties, bountyDbComp.Statuses, bountyDbComp.History, untilNextSkip, nextPrintTime));
    }

    private void UpdateBounty()
    {
        var query = EntityQueryEnumerator<StationCargoBountyDatabaseComponent>();
        while (query.MoveNext(out var bountyDatabase))
        {
            bountyDatabase.CheckedBounties.Clear();
        }
    }

    private void PlayDenySound(Entity<CargoBountyConsoleComponent> ent)
    {
        if (Timing.CurTime < ent.Comp.NextDenySoundTime)
            return;

        ent.Comp.NextDenySoundTime = Timing.CurTime + ent.Comp.DenySoundDelay;
        _audio.PlayPvs(ent.Comp.DenySound, ent.Owner);
    }
}
