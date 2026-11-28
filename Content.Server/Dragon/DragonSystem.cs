using Content.Server.Fluids.EntitySystems;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Server.Popups;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Dragon;
using Content.Shared.Gibbing;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Zombies;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server.Dragon;

public sealed partial class DragonSystem : EntitySystem
{
    [Dependency] private CarpRiftsConditionSystem _carpRifts = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private IGameTiming _timing = default!;


    [Dependency] private EntityQuery<CarpRiftsConditionComponent> _carpRiftsConditionQuery = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DragonSpawnRiftAbilityComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            // At max rifts
            if (comp.Rifts.Count >= comp.MaximumRifts)
                continue;

            // If there's an active rift don't accumulate.
            if (_timing.CurTime < comp.TimeToSpawnNextRiftBy)
                continue;

            // This should only trigger on the final tick, maybe the tick before if the two timer are slightly out of sync.
            if (TryComp<DragonRiftComponent>(comp.Rifts[^1], out var rift) && rift.State != DragonRiftState.Finished)
                continue;

            if (!TryComp<ActionComponent>(uid, out var actionComp)
                || actionComp.AttachedEntity == null)
                continue;

            if (TryComp<DragonComponent>(actionComp.AttachedEntity, out var dragonComp))
                Roar((actionComp.AttachedEntity.Value, dragonComp), Transform(actionComp.AttachedEntity.Value).Coordinates);

            var smoke = SpawnAtPosition(comp.SmokePrototype, Transform(actionComp.AttachedEntity.Value).Coordinates);
            if (TryComp<SmokeComponent>(smoke, out var smokeComp))
                _smoke.StartSmoke(smoke, comp.SmokeSolution, smokeComp.Duration, smokeComp.SpreadAmount, smokeComp);

            _gibbing.Gib(actionComp.AttachedEntity.Value);
        }
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<DragonSpawnRiftAbilityComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.TimeToSpawnNextRiftBy = _timing.CurTime + ent.Comp.TimeToFinishRift;
        if (!TryComp<ActionComponent>(ent, out var actionComp)
            || actionComp.AttachedEntity == null)
            return;
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<DragonComponent> ent, ref MapInitEvent args)
    {
        Roar(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<DragonSpawnRiftAbilityComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<ActionComponent>(ent, out var actionComp) || actionComp.AttachedEntity == null)
            return;

        if (HasComp<DragonHasRiftsComponent>(actionComp.AttachedEntity.Value))
        {
            DeleteRifts(actionComp.AttachedEntity.Value, false);
            RemComp<DragonHasRiftsComponent>(actionComp.AttachedEntity.Value);
        }
    }

    [SubscribeLocalEvent]
    private void OnSpawnRift(Entity<DragonSpawnRiftAbilityComponent> ent, ref DragonSpawnRiftActionEvent args)
    {
        if (!TryComp<ActionComponent>(ent, out var actionComp)
            || actionComp.AttachedEntity == null)
            return;

        var dragon = actionComp.AttachedEntity.Value;

        if (_status.HasStatusEffect(dragon, MovementModStatusSystem.StatusEffectWeakened))
        {
            _popup.PopupEntity(Loc.GetString("carp-rift-weakened"), dragon, dragon);
            return;
        }

        if (ent.Comp.Rifts.Count >= ent.Comp.MaximumRifts)
        {
            _popup.PopupEntity(Loc.GetString("carp-rift-max"), dragon, dragon);
            return;
        }

        if (ent.Comp.Rifts.Count > 0 && TryComp<DragonRiftComponent>(ent.Comp.Rifts[^1], out var rift) && rift.State != DragonRiftState.Finished)
        {
            _popup.PopupEntity(Loc.GetString("carp-rift-duplicate"), dragon, dragon);
            return;
        }

        var xform = Transform(dragon);

        // assuming the rift fully finishes this should be when the dragon would gib.
        // if the rift is destroyed it will change the time to earlier.
        ent.Comp.TimeToSpawnNextRiftBy = _timing.CurTime + ent.Comp.TimeToPlaceRift + ent.Comp.TimeToFinishRift;

        var position = _transform.GetWorldPosition(xform);

        // no loc as checked in action
        if (xform.GridUid == null)
            return;

        var comp = EnsureComp<DragonHasRiftsComponent>(actionComp.AttachedEntity.Value);
        comp.ActionEntity = ent.Owner;

        _faction.AddFaction(actionComp.AttachedEntity.Value, ent.Comp.Faction);

        var carpUid = Spawn(ent.Comp.RiftPrototype, new MapCoordinates(position, xform.MapID), rotation: Transform(xform.GridUid.Value).LocalRotation);

        ent.Comp.Rifts.Add(carpUid);
        var riftComp = EnsureComp<DragonRiftComponent>(carpUid);
        riftComp.Dragon = dragon;
        riftComp.FinishTime = _timing.CurTime + ent.Comp.TimeToFinishRift;
        riftComp.TimeToFinish = ent.Comp.TimeToFinishRift;
        riftComp.NextSpawn = _timing.CurTime + ent.Comp.SpawnCooldown;
        riftComp.SpawnCooldown = ent.Comp.SpawnCooldown;
        riftComp.Spawn = ent.Comp.Spawn ?? riftComp.Spawn;
        riftComp.AnnouncementSound = ent.Comp.AnnouncementSound;
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<DragonHasRiftsComponent> ent, ref MobStateChangedEvent args)
    {
        // Deletes all rifts after dying
        if (args.NewMobState != MobState.Dead)
            return;

        // objective is explicitly not reset so that it will show how many you got before dying in round end text
        DeleteRifts(ent.AsNullable(), false);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<DragonComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (ent.Comp.SoundDeath != null)
            _audio.PlayPvs(ent.Comp.SoundDeath, ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnZombified(Entity<DragonSpawnRiftAbilityComponent> ent, ref EntityZombifiedEvent args)
    {
        if (!TryComp<ActionComponent>(ent, out var actionComp) || actionComp.AttachedEntity == null)
            return;

        // prevent carp attacking zombie dragon
        _faction.AddFaction(actionComp.AttachedEntity.Value, ent.Comp.Faction);
    }

    private void Roar(Entity<DragonComponent> ent, EntityCoordinates? coords = null)
    {
        if (ent.Comp.SoundRoar != null)
        {
            if (coords != null)
                _audio.PlayPvs(ent.Comp.SoundRoar, coords.Value);
            else
                _audio.PlayPvs(ent.Comp.SoundRoar, ent);
        }
    }

    /// <summary>
    /// Delete all rifts this dragon made.
    /// </summary>
    /// <param name="uid">Entity id of the dragon</param>
    /// <param name="resetRole">If true, the role's rift count will be reset too</param>
    /// <param name="comp">The dragon component</param>
    public void DeleteRifts(Entity<DragonHasRiftsComponent?> ent, bool resetRole)
    {
        if (!Resolve(ent.Owner, ref ent.Comp))
            return;

        if (ent.Comp.ActionEntity == null)
            return;

        if (!TryComp<DragonSpawnRiftAbilityComponent>(ent.Comp.ActionEntity, out var comp))
            return;

        foreach (var rift in comp.Rifts)
        {
            QueueDel(rift);
        }

        comp.Rifts.Clear();

        // stop here if not trying to reset the objective's rift count
        if (!resetRole || !_mind.TryGetMind(ent.Owner, out _, out var mind))
            return;

        foreach (var objId in mind.Objectives)
        {
            if (_carpRiftsConditionQuery.TryGetComponent(objId, out var obj))
            {
                _carpRifts.ResetRifts(objId, obj);
                break;
            }
        }
    }

    /// <summary>
    /// Increment the dragon role's charged rift count.
    /// </summary>
    public void RiftCharged(Entity<DragonHasRiftsComponent?> ent)
    {
        if (!Resolve(ent.Owner, ref ent.Comp))
            return;

        if (ent.Comp.ActionEntity == null)
            return;

        if (!TryComp<DragonSpawnRiftAbilityComponent>(ent.Comp.ActionEntity, out var comp))
            return;

        comp.TimeToSpawnNextRiftBy = _timing.CurTime + comp.TimeToFinishRift;

        if (!_mind.TryGetMind(ent.Owner, out _, out var mind))
            return;

        foreach (var objId in mind.Objectives)
        {
            if (_carpRiftsConditionQuery.TryGetComponent(objId, out var obj))
            {
                _carpRifts.RiftCharged(objId, obj);
                break;
            }
        }
    }

    /// <summary>
    /// Do everything that needs to happen when a rift gets destroyed by the crew.
    /// </summary>
    public void RiftDestroyed(Entity<DragonHasRiftsComponent?> ent)
    {
        if (!Resolve(ent.Owner, ref ent.Comp))
            return;

        if (ent.Comp.ActionEntity == null)
            return;

        if (!TryComp<DragonSpawnRiftAbilityComponent>(ent.Comp.ActionEntity, out var comp))
            return;

        comp.TimeToSpawnNextRiftBy = _timing.CurTime + comp.TimeToFinishRift;

        if (_status.HasStatusEffect(ent.Owner, MovementModStatusSystem.StatusEffectWeakened))
            return;

        _movementMod.TryUpdateMovementSpeedModDuration(ent.Owner, MovementModStatusSystem.StatusEffectWeakened, comp.WeakenedDuration, comp.WeakenedSlowdown);
        _popup.PopupEntity(Loc.GetString("carp-rift-destroyed"), ent.Owner, ent.Owner);
    }
}
