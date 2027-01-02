using System.Linq;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Popups;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server.Silicons.Laws;

/// <summary>
/// Handles law uploads from boards inserted into silicon law updater consoles.
/// </summary>
public sealed partial class SiliconLawUpdaterSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSiliconLawSystem _siliconLaw = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SiliconLawUpdaterComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<SiliconLawUpdaterComponent, EntInsertedIntoContainerMessage>(OnInserted);
    }

    /// <summary>
    /// Rejects uploads to subverted silicons when the inserted board is not authorized for them.
    /// </summary>
    private void OnInsertAttempt(Entity<SiliconLawUpdaterComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled || !TryComp<SiliconLawProviderComponent>(args.Item, out var boardProvider) ||
            !GetTargets(ent).Any(target => target.Comp?.Subverted == true) || CanUploadToSubverted(args.Item, boardProvider))
            return;

        args.Cancelled = true;
        _popup.PopupEntity(Loc.GetString("silicon-law-updater-failed-corrupted-memory-blocks"), ent.Owner, args.User, PopupType.SmallCaution);
    }

    /// <summary>
    /// Uploads the inserted board's laws to eligible silicons and consumes exhausted emagged boards.
    /// </summary>
    private void OnInserted(Entity<SiliconLawUpdaterComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!TryComp<SiliconLawProviderComponent>(args.Entity, out var boardProvider))
            return;

        var targets = GetTargets(ent);
        if (targets.Count == 0)
            return;

        var hasSubvertedTargets = targets.Any(target => target.Comp?.Subverted == true);
        if (hasSubvertedTargets && !CanUploadToSubverted(args.Entity, boardProvider))
        {
            _popup.PopupEntity(Loc.GetString("silicon-law-updater-failed-corrupted-memory-blocks"), ent.Owner, PopupType.SmallCaution);
            return;
        }

        foreach (var target in targets)
        {
            _siliconLaw.SetProviderLawset(target, boardProvider.Lawset);
        }

        if (!hasSubvertedTargets || !TryComp<SiliconLawBoardComponent>(args.Entity, out var boardComp) ||
            !boardComp.Emagged || boardComp.UnlimitedUses || boardComp.SubvertedUses <= 0)
            return;

        boardComp.SubvertedUses--;
        if (boardComp.SubvertedUses > 0)
            return;

        var board = args.Entity;
        var container = args.Container;
        Timer.Spawn(100, () => ConsumeBoard(board, container));
    }

    /// <summary>
    /// Checks whether a board is allowed to upload laws to subverted silicons.
    /// </summary>
    private bool CanUploadToSubverted(EntityUid board, SiliconLawProviderComponent provider)
    {
        return provider.AllowSubvertedUpload ||
               TryComp<SiliconLawBoardComponent>(board, out var boardComp) && boardComp.Emagged;
    }

    /// <summary>
    /// Replaces an exhausted emagged board with its configured spent item if it is still in the console.
    /// </summary>
    private void ConsumeBoard(EntityUid board, BaseContainer container)
    {
        if (!TryComp<SiliconLawBoardComponent>(board, out var boardComp) || !boardComp.Emagged ||
            boardComp.UnlimitedUses || boardComp.SubvertedUses > 0)
            return;

        var itemAfterUse = boardComp.ItemAfterUse;
        if (!_containers.TryGetContainer(container.Owner, container.ID, out var liveContainer) ||
            !_containers.Remove(board, liveContainer))
            return;

        QueueDel(board);
        SpawnInContainerOrDrop(itemAfterUse, liveContainer.Owner, liveContainer.ID);
    }

    /// <summary>
    /// Gets law providers configured for this updater that belong to its station, or its map when stationless.
    /// </summary>
    private List<Entity<SiliconLawProviderComponent?>> GetTargets(Entity<SiliconLawUpdaterComponent> ent)
    {
        var targets = new List<Entity<SiliconLawProviderComponent?>>();
        var station = _station.GetOwningStation(ent.Owner);
        var map = Transform(ent).MapID;
        var query = EntityQueryEnumerator<SiliconLawProviderComponent, SiliconLawBoundComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var provider, out _, out var xform))
        {
            if (!ent.Comp.Components.Values.All(component => HasComp(uid, component.Component.GetType())))
                continue;

            if ((station != null && _station.GetOwningStation(uid, xform) != station) ||
                (station == null && xform.MapID != map))
                continue;

            targets.Add((uid, provider));
        }

        return targets;
    }

}
