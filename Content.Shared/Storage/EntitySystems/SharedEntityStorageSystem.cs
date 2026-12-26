using System.Linq;
using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Destructible;
using Content.Shared.Explosion;
using Content.Shared.Foldable;
using Content.Shared.Hands.Components;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Movement.Events;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Wall;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Storage.EntitySystems;

public abstract partial class SharedEntityStorageSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedJointSystem _joints = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] private WeldableSystem _weldable = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    [Dependency] private EntityQuery<EntityStorageComponent> _storageQuery = default!;

    public const string ContainerName = "entity_storage";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityStorageComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<EntityStorageComponent, ComponentStartup>(OnComponentStartup);
        SubscribeLocalEvent<EntityStorageComponent, ActivateInWorldEvent>(OnInteract, after: new[] { typeof(LockSystem) });
        SubscribeLocalEvent<EntityStorageComponent, LockToggleAttemptEvent>(OnLockToggleAttempt);
        SubscribeLocalEvent<EntityStorageComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<EntityStorageComponent, GetVerbsEvent<InteractionVerb>>(AddToggleOpenVerb);
        SubscribeLocalEvent<EntityStorageComponent, ContainerRelayMovementEntityEvent>(OnRelayMovement);
        SubscribeLocalEvent<EntityStorageComponent, FoldAttemptEvent>(OnFoldAttempt);

        SubscribeLocalEvent<EntityStorageComponent, WeldableAttemptEvent>(OnWeldableAttempt);
        SubscribeLocalEvent<EntityStorageComponent, BeforeExplodeEvent>(OnExploded);

        SubscribeLocalEvent<InsideEntityStorageComponent, EntGotRemovedFromContainerMessage>(OnRemoved);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.ToggleOpenStorage, new PointerInputCmdHandler(HandleToggleContainerKeybind))
            .Register<SharedEntityStorageSystem>();
    }

    #region Subscriptions

    protected virtual void OnComponentInit(EntityUid uid, EntityStorageComponent component, ComponentInit args)
    {
        component.Contents = _container.EnsureContainer<Container>(uid, ContainerName);
        component.Contents.ShowContents = component.ShowContents;
        component.Contents.OccludesLight = component.OccludesLight;
    }

    private void OnComponentStartup(EntityUid uid, EntityStorageComponent component, ComponentStartup args)
    {
        _appearance.SetData(uid, StorageVisuals.Open, component.Open);
    }

    private void OnInteract(EntityUid uid, EntityStorageComponent component, ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        ToggleOpen(args.User, uid, component);
    }

    private void OnLockToggleAttempt(EntityUid uid, EntityStorageComponent target, ref LockToggleAttemptEvent args)
    {
        // Cannot (un)lock open lockers.
        if (target.Open)
            args.Cancelled = true;

        // Cannot (un)lock from the inside. Maybe a bad idea? Security jocks could trap nerds in lockers?
        if (target.Contents.Contains(args.User))
            args.Cancelled = true;
    }

    private void OnDestruction(EntityUid uid, EntityStorageComponent component, DestructionEventArgs args)
    {
        component.Open = true;
        Dirty(uid, component);
        if (!component.DeleteContentsOnDestruction)
        {
            EmptyContents(uid, component);
            return;
        }

        foreach (var ent in new List<EntityUid>(component.Contents.ContainedEntities))
        {
            Del(ent);
        }
    }

    private void OnRelayMovement(EntityUid uid, EntityStorageComponent component, ref ContainerRelayMovementEntityEvent args)
    {
        if (!component.Contents.Contains(args.Entity) &&
            !HasComp<HandsComponent>(args.Entity))
            return;

        if (!_actionBlocker.CanMove(args.Entity))
            return;

        if (_timing.CurTime < component.NextInternalOpenAttempt)
            return;

        component.NextInternalOpenAttempt = _timing.CurTime + component.InternalOpenAttemptDelay;
        Dirty(uid, component);

        if (component.OpenOnMove)
            TryOpenStorage(args.Entity, uid);
    }

    private void OnFoldAttempt(EntityUid uid, EntityStorageComponent component, ref FoldAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        args.Cancelled = component.Open || component.Contents.ContainedEntities.Count != 0;
    }

    private void OnWeldableAttempt(EntityUid uid, EntityStorageComponent component, WeldableAttemptEvent args)
    {
        if (component.Open)
        {
            args.Cancel();
            return;
        }

        if (component.Contents.Contains(args.User))
        {
            var msg = Loc.GetString("entity-storage-component-already-contains-user-message");
            Popup.PopupEntity(msg, args.User, args.User);
            args.Cancel();
        }
    }

    private void OnExploded(Entity<EntityStorageComponent> ent, ref BeforeExplodeEvent args)
    {
        args.Contents.AddRange(ent.Comp.Contents.ContainedEntities);
    }

    private void OnRemoved(EntityUid uid, InsideEntityStorageComponent component, EntGotRemovedFromContainerMessage args)
    {
        if (_timing.ApplyingState)
            return; // the component removal is already networked on its own

        if (args.Container.Owner != component.Storage)
            return;

        RemComp(uid, component);
    }

    private void AddToggleOpenVerb(EntityUid uid, EntityStorageComponent component, GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (!CanOpen(args.User, args.Target, silent: true, component))
            return;

        InteractionVerb verb = new();
        if (component.Open)
        {
            verb.Text = Loc.GetString("verb-common-close");
            verb.Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/close.svg.192dpi.png"));
        }
        else
        {
            verb.Text = Loc.GetString("verb-common-open");
            verb.Icon = new SpriteSpecifier.Texture(
                new("/Textures/Interface/VerbIcons/open.svg.192dpi.png"));
        }
        verb.Act = () => ToggleOpen(args.User, args.Target, component);
        args.Verbs.Add(verb);
    }

    private bool HandleToggleContainerKeybind(ICommonSession? playerSession, EntityCoordinates coordinates, EntityUid _)
    {
        if (playerSession?.AttachedEntity is not { Valid: true } player || !Exists(player))
            return false;

        if (!coordinates.IsValid(EntityManager))
        {
            Log.Info($"Invalid Coordinates: client={playerSession}, coords={coordinates}");
            return true;
        }

        if (_rateLimit.CountAction(playerSession, "Interaction") != RateLimitStatus.Allowed)
            return true;

        if (!_actionBlocker.CanComplexInteract(player))
            return false;

        var entities = _lookup.GetEntitiesInRange(coordinates,
            .18f,
            LookupFlags.Uncontained
        );

        EntityUid? toToggle = null;
        EntityStorageComponent? comp = null;
        float? toggleDistance = null;

        foreach (var uid in entities)
        {
            if (!_storageQuery.TryComp(uid, out var curComp))
                continue;

            if (!_actionBlocker.CanInteract(player, uid)
                || !_interaction.InRangeAndAccessible(player, uid))
                continue;

            if ((!coordinates.TryDistance(EntityManager, Transform(uid).Coordinates, out var curDistance)
                 || curDistance > toggleDistance)
                 && toggleDistance != null)
                continue;

            toggleDistance = curDistance;
            toToggle = uid;
            comp =  curComp;
        }

        if (toToggle is null || comp is null)
            return false;

        if (IsClientSide(toToggle.Value))
        {
            Log.Warning($"Client sent interaction with client-side entity. Session={playerSession}, Uid={toToggle.Value}");
            return false;
        }

        ToggleOpen(player, toToggle.Value, comp);
        _interaction.DoContactInteraction(player, toToggle.Value);

        return false;
    }
    #endregion

    #region API
    public void ToggleOpen(EntityUid user, EntityUid target, EntityStorageComponent? component = null)
    {
        if (!Resolve(target, ref component))
            return;

        if (component.Open)
        {
            TryCloseStorage(target, user);
        }
        else
        {
            TryOpenStorage(user, target);
        }
    }

    public void EmptyContents(EntityUid uid, EntityStorageComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        var uidXform = Transform(uid);
        var containedArr = component.Contents.ContainedEntities.ToArray();
        foreach (var contained in containedArr)
        {
            Remove(contained, uid, component, uidXform);
        }
    }

    public void OpenStorage(Entity<EntityStorageComponent?> target, EntityUid? user = null)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (target.Comp.Open)
            return;

        var beforeev = new StorageBeforeOpenEvent(user);
        RaiseLocalEvent(target, ref beforeev);
        target.Comp.Open = true;
        Dirty(target);
        EmptyContents(target, target.Comp);
        ModifyComponents(target, target.Comp);
        _audio.PlayLocal(target.Comp.OpenSound, target, user);
        ReleaseGas(target, target.Comp);
        var afterev = new StorageAfterOpenEvent(user);
        RaiseLocalEvent(target, ref afterev);
    }

    public void CloseStorage(Entity<EntityStorageComponent?> target, EntityUid? user = null)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (!target.Comp.Open)
            return;

        // Prevent the container from closing if it is queued for deletion. This is so that the container-emptying
        // behaviour of DestructionEventArgs is respected. This exists because malicious players were using
        // destructible boxes to delete entities by having two players simultaneously destroy and close the box in
        // the same tick.
        if (EntityManager.IsQueuedForDeletion(target))
            return;

        target.Comp.Open = false;
        Dirty(target);

        var entities = _lookup.GetEntitiesInRange(
            new EntityCoordinates(target, target.Comp.EnteringOffset),
            target.Comp.EnteringRange,
            LookupFlags.Approximate | LookupFlags.Dynamic | LookupFlags.Sundries
        );

        // Don't insert the container into itself.
        entities.Remove(target);

        var ev = new StorageBeforeCloseEvent(user, entities, []);
        RaiseLocalEvent(target, ref ev);

        foreach (var entity in ev.Contents)
        {
            if (!ev.BypassChecks.Contains(entity) && !CanInsert(entity, target, target.Comp))
                continue;

            if (!AddToContents(entity, target, target.Comp))
                continue;

            if (target.Comp.Contents.ContainedEntities.Count >= target.Comp.Capacity)
                break;
        }

        if (LifeStage(target) >= EntityLifeStage.MapInitialized) // stop mappers from serializing air in locker
            TakeGas(target, target.Comp);

        ModifyComponents(target, target.Comp);
        _audio.PlayLocal(target.Comp.CloseSound, target, user);

        var afterev = new StorageAfterCloseEvent(user);
        RaiseLocalEvent(target, ref afterev);
    }

    public bool Insert(EntityUid toInsert, EntityUid container, EntityStorageComponent? component = null)
    {
        if (!Resolve(container, ref component))
            return false;

        if (component.Open)
        {
            TransformSystem.DropNextTo(toInsert, container);
            return true;
        }

        // TODO: This should be done automatically for all containers
        _joints.RecursiveClearJoints(toInsert);
        if (!_container.Insert(toInsert, component.Contents))
            return false;

        var inside = EnsureComp<InsideEntityStorageComponent>(toInsert);
        inside.Storage = container;
        Dirty(toInsert, inside);
        return true;
    }

    public bool Remove(EntityUid toRemove, EntityUid container, EntityStorageComponent? component = null, TransformComponent? xform = null)
    {
        if (!Resolve(container, ref xform, false))
            return false;

        if (!Resolve(container, ref component))
            return false;

        // Get our new parent: either the grid the entity is on, or the
        var newParent = xform.GridUid ?? xform.MapUid;
        if (!TryComp(newParent, out TransformComponent? parentXform))
            return false;

        // Reparent the removed entity to our grid, or the map!
        var (pos, rot) = TransformSystem.GetWorldPositionRotation(xform);
        pos += rot.RotateVec(component.EnteringOffset);
        pos = Vector2.Transform(pos, TransformSystem.GetInvWorldMatrix(parentXform));
        if (!_container.Remove(toRemove, component.Contents, destination: new(newParent.Value, pos)))
            return false;

        if (_container.IsEntityInContainer(container)
            && _container.TryGetOuterContainer(container, Transform(container), out var outerContainer))
        {
            var attemptEvent = new EntityStorageIntoContainerAttemptEvent(outerContainer);
            RaiseLocalEvent(outerContainer.Owner, ref attemptEvent);
            if (!attemptEvent.Cancelled)
            {
                _container.Insert(toRemove, outerContainer);
                return true;
            }
        }

        RemComp<InsideEntityStorageComponent>(toRemove);
        return true;
    }

    public bool CanInsert(EntityUid toInsert, EntityUid container, EntityStorageComponent? component = null)
    {
        if (!Resolve(container, ref component))
            return false;

        if (component.Open)
            return true;

        if (component.Contents.ContainedEntities.Count >= component.Capacity)
            return false;

        var aabb = _lookup.GetAABBNoContainer(toInsert, Vector2.Zero, 0);
        if (component.MaxSize < aabb.Size.X || component.MaxSize < aabb.Size.Y)
            return false;

        // Allow other systems to prevent inserting the item: e.g. the item is actually a ghost.
        var attemptEvent = new InsertIntoEntityStorageAttemptEvent(component.Contents, toInsert);
        RaiseLocalEvent(toInsert, ref attemptEvent);

        if (attemptEvent.Cancelled)
            return false;

        // Allow other components on the container to prevent inserting the item: e.g. the container is folded
        var containerAttemptEvent = new EntityStorageInsertedIntoAttemptEvent(component.Contents, toInsert);
        RaiseLocalEvent(container, ref containerAttemptEvent);

        if (containerAttemptEvent.Cancelled)
            return false;

        // Check the whitelist/blacklist.
        return _whitelistSystem.CheckBoth(toInsert, component.Blacklist, component.Whitelist);
    }

    public bool TryOpenStorage(EntityUid user, EntityUid target, bool silent = false, bool requireHandsOverride = false)
    {
        if (!CanOpen(user, target, silent, requireHandsOverride: requireHandsOverride))
            return false;

        OpenStorage(target, user);
        return true;
    }

    public bool TryCloseStorage(EntityUid target, EntityUid? user = null)
    {
        if (!CanClose(target, user))
        {
            return false;
        }

        CloseStorage(target, user);
        return true;
    }

    public bool IsOpen(EntityUid target, EntityStorageComponent? component = null)
    {
        if (!Resolve(target, ref component))
            return false;

        return component.Open;
    }

    public bool CanOpen(EntityUid user, EntityUid target, bool silent = false, EntityStorageComponent? component = null, bool requireHandsOverride = false)
    {
        if (!Resolve(target, ref component, logMissing: false))
            return false;

        if (!component.Contents.Contains(user) &&
            !HasComp<HandsComponent>(user)
            && !requireHandsOverride)
            return false;

        if (_weldable.IsWelded(target))
        {
            if (!silent && !component.Contents.Contains(user))
                Popup.PopupEntity(Loc.GetString("entity-storage-component-welded-shut-message"), target, user);

            return false;
        }

        //Checks to see if the opening position, if offset, is inside of a wall.
        if (component.EnteringOffset != new Vector2(0, 0) && !HasComp<WallMountComponent>(target)) //if the entering position is offset
        {
            var newCoords = new EntityCoordinates(target, component.EnteringOffset);
            if (!_interaction.InRangeUnobstructed(target, newCoords, 0, collisionMask: component.EnteringOffsetCollisionFlags))
            {
                if (!silent && _net.IsServer)
                    Popup.PopupEntity(Loc.GetString("entity-storage-component-cannot-open-no-space"), target);
                return false;
            }
        }

        var ev = new StorageOpenAttemptEvent(user, silent);
        RaiseLocalEvent(target, ref ev, true);

        return !ev.Cancelled;
    }

    public bool CanClose(EntityUid target, EntityUid? user = null, bool silent = false)
    {
        var ev = new StorageCloseAttemptEvent(user);
        RaiseLocalEvent(target, ref ev, silent);

        return !ev.Cancelled;
    }

    public bool AddToContents(EntityUid toAdd, EntityUid container, EntityStorageComponent? component = null)
    {
        if (!Resolve(container, ref component))
            return false;

        if (toAdd == container)
            return false;

        return Insert(toAdd, container, component);
    }

    private void ModifyComponents(EntityUid uid, EntityStorageComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (!component.IsCollidableWhenOpen && TryComp<FixturesComponent>(uid, out var fixtures) &&
            fixtures.Fixtures.Count > 0)
        {
            // currently only works for single-fixture entities. If they have more than one fixture, then
            // RemovedMasks needs to be tracked separately for each fixture, using a fixture Id Dictionary. Also the
            // fixture IDs probably cant be automatically generated without causing issues, unless there is some
            // guarantee that they will get deserialized with the same auto-generated ID when saving+loading the map.
            var fixture = fixtures.Fixtures.First();

            if (component.Open)
            {
                component.RemovedMasks = fixture.Value.CollisionLayer & component.MasksToRemove;
                _physics.SetCollisionLayer(uid, fixture.Key, fixture.Value, fixture.Value.CollisionLayer & ~component.MasksToRemove,
                    manager: fixtures);
            }
            else
            {
                _physics.SetCollisionLayer(uid, fixture.Key, fixture.Value, fixture.Value.CollisionLayer | component.RemovedMasks,
                    manager: fixtures);
                component.RemovedMasks = 0;
            }
        }

        _appearance.SetData(uid, StorageVisuals.Open, component.Open);
        _appearance.SetData(uid, StorageVisuals.HasContents, component.Contents.ContainedEntities.Count > 0);
    }

    protected virtual void TakeGas(EntityUid uid, EntityStorageComponent component) { }

    public virtual void ReleaseGas(EntityUid uid, EntityStorageComponent component) { }

    #endregion
}
