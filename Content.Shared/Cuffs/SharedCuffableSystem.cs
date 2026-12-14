using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Alert;
using Content.Shared.Buckle.Components;
using Content.Shared.CombatMode;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Execution;
using Content.Shared.FixedPoint;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Content.Shared.Rejuvenate;
using Content.Shared.Timing.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events;
using JetBrains.Annotations;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Robust.Shared.Network;
using PullableComponent = Content.Shared.Movement.Pulling.Components.PullableComponent;

namespace Content.Shared.Cuffs;

public abstract partial class SharedCuffableSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedVirtualItemSystem _virtualItem = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _delay = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;

    public override void Initialize()
    {
        base.Initialize();
        InitializeRelay();

        SubscribeLocalEvent<CuffableComponent, DropAttemptEvent>(CheckAct);
        SubscribeLocalEvent<CuffableComponent, PickupAttemptEvent>(CheckAct);
        SubscribeLocalEvent<CuffableComponent, AttackAttemptEvent>(CheckAct);
        SubscribeLocalEvent<CuffableComponent, UseAttemptEvent>(CheckAct);
    }

    [SubscribeLocalEvent]
    private void CheckInteract(Entity<CuffableComponent> ent, ref InteractionAttemptEvent args)
    {
        if (!ent.Comp.CanStillInteract)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnUncuffAttempt(ref UncuffAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!Exists(args.User) || Deleted(args.User))
        {
            // Should this even be possible?
            args.Cancelled = true;
            return;
        }

        // If the user is the target, special logic applies.
        // This is because the CanInteract blocking of the cuffs prevents self-uncuff.
        if (args.User == args.Target)
        {
            if (!TryComp<CuffableComponent>(args.User, out var cuffable))
            {
                DebugTools.Assert($"{args.User} tried to uncuff themselves but they are not cuffable.");
                return;
            }

            // We temporarily allow interactions so the cuffable system does not block itself.
            // It's assumed that this will always be false.
            // Otherwise they would not be trying to uncuff themselves.
            cuffable.CanStillInteract = true;
            Dirty(args.User, cuffable);

            if (!_actionBlocker.CanInteract(args.User, args.User))
                args.Cancelled = true;

            cuffable.CanStillInteract = false;
            Dirty(args.User, cuffable);
        }
        else
        {
            // Check if the user can interact.
            if (!_actionBlocker.CanInteract(args.User, args.Target))
                args.Cancelled = true;
        }

        if (args.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("cuffable-component-cannot-interact-message"), args.Target, args.User);
        }
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<CuffableComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Container = _container.EnsureContainer<Container>(ent, Factory.GetComponentName(ent.Comp.GetType()));
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<CuffableComponent> ent, ref RejuvenateEvent args)
    {
        _container.EmptyContainer(ent.Comp.Container, true);
    }

    [SubscribeLocalEvent]
    private void OnCuffsRemovedFromContainer(Entity<CuffableComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        if (args.Container.ID != ent.Comp.Container?.ID)
            return;

        _virtualItem.DeleteInHandsMatching(ent, args.Entity);

        var evCuffs = new CuffsRemovedEvent(ent.Owner);
        RaiseLocalEvent(args.Entity, ref evCuffs);

        UpdateCuffState(ent);
    }

    [SubscribeLocalEvent]
    private void OnCuffsInsertedIntoContainer(Entity<CuffableComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container == ent.Comp.Container)
            UpdateCuffState(ent);
    }

    public void UpdateCuffState(Entity<CuffableComponent> ent)
    {
        var component = ent.Comp;
        var canInteract = TryComp(ent, out HandsComponent? hands) && hands.Hands.Count > component.CuffedHandCount;

        if (canInteract == component.CanStillInteract)
            return;

        component.CanStillInteract = canInteract;
        Dirty(ent);
        _actionBlocker.UpdateCanMove(ent);

        if (component.CanStillInteract)
            _alerts.ClearAlert(ent.Owner, component.CuffedAlert);
        else
            _alerts.ShowAlert(ent.Owner, component.CuffedAlert);

        var ev = new CuffedStateChangeEvent();
        RaiseLocalEvent(ent, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnBeingPulledAttempt(Entity<CuffableComponent> ent, ref BeingPulledAttemptEvent args)
    {
        if (!TryComp<PullableComponent>(ent, out var pullable))
            return;

        if (pullable.Puller != null && !ent.Comp.CanStillInteract) // If we are being pulled already and cuffed, we can't get pulled again.
            args.Cancel();
    }

    private void OnBuckleAttempt(Entity<CuffableComponent> ent, EntityUid? user, ref bool cancelled, bool buckling, bool popup)
    {
        if (cancelled || user != ent.Owner)
            return;

        if (!TryComp<HandsComponent>(ent, out var hands) || ent.Comp.CuffedHandCount < hands.Count)
            return;

        cancelled = true;
        if (!popup)
            return;

        var message = buckling
            ? Loc.GetString("handcuff-component-cuff-interrupt-buckled-message")
            : Loc.GetString("handcuff-component-cuff-interrupt-unbuckled-message");

        _popup.PopupEntity(message, ent, user);
    }

    [SubscribeLocalEvent]
    private void OnBuckleAttemptEvent(Entity<CuffableComponent> ent, ref BuckleAttemptEvent args)
    {
        OnBuckleAttempt(ent, args.User, ref args.Cancelled, true, args.Popup);
    }

    [SubscribeLocalEvent]
    private void OnUnbuckleAttemptEvent(Entity<CuffableComponent> ent, ref UnbuckleAttemptEvent args)
    {
        OnBuckleAttempt(ent, args.User, ref args.Cancelled, false, args.Popup);
    }

    [SubscribeLocalEvent]
    private void OnPullStarted(Entity<CuffableComponent> ent, ref PullStartedMessage args)
    {
        if (!ent.Comp.CanStillInteract)
            _actionBlocker.UpdateCanMove(ent);
    }

    [SubscribeLocalEvent]
    private void OnPullStopped(Entity<CuffableComponent> ent, ref PullStoppedMessage args)
    {
        if (!ent.Comp.CanStillInteract)
            _actionBlocker.UpdateCanMove(ent);
    }

    [SubscribeLocalEvent]
    private void HandleMoveAttempt(Entity<CuffableComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.CanStillInteract || !TryComp(ent, out PullableComponent? pullable) || !pullable.BeingPulled)
            return;

        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void HandleStopPull(Entity<CuffableComponent> ent, ref AttemptStopPullingEvent args)
    {
        if (args.User == null || !Exists(args.User.Value))
            return;

        if (args.User.Value == ent.Owner && !ent.Comp.CanStillInteract)
        {
            //TODO: UX feedback. Simply blocking the normal interaction feels like an interface bug

            args.Cancelled = true;
        }

    }

    [SubscribeLocalEvent]
    private void OnRemoveCuffsAlert(Entity<CuffableComponent> ent, ref RemoveCuffsAlertEvent args)
    {
        if (args.Handled)
            return;
        TryUncuff(ent.AsNullable(), ent.Owner);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void AddUncuffVerb(Entity<CuffableComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        // Can the user access the cuffs, and is there even anything to uncuff?
        if (!args.CanAccess || ent.Comp.CuffedHandCount == 0 || args.Hands == null)
            return;

        var user = args.User;

        // We only check can interact if the user is not uncuffing themselves. As a result, the verb will show up
        // when the user is incapacitated & trying to uncuff themselves, but TryUncuff() will still fail when
        // attempted.
        if (user != args.Target && !args.CanInteract)
            return;

        Verb verb = new()
        {
            Act = () => TryUncuff(ent.AsNullable(), user),
            DoContactInteraction = true,
            Text = Loc.GetString("uncuff-verb-get-data-text")
        };
        //TODO VERB ICON add uncuffing symbol? may re-use the alert symbol showing that you are currently cuffed?
        args.Verbs.Add(verb);
    }

    [SubscribeLocalEvent]
    private void OnCuffableDoAfter(Entity<CuffableComponent> cuffed, ref UnCuffDoAfterEvent args)
    {
        if (args.Handled || cuffed != args.Args.Target || args.Args.Used is not { } used)
            return;
        args.Handled = true;

        var user = args.Args.User;

        if (!args.Cancelled)
            Uncuff(cuffed.AsNullable(), user, used);
        else
            _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-fail-message"), user, user);
    }

    [SubscribeLocalEvent]
    private void OnCuffAfterInteract(Entity<HandcuffComponent> cuff, ref AfterInteractEvent args)
    {
        if (args.Target is not { Valid: true } target)
            return;

        if (!args.CanReach)
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-too-far-away-error"), args.User, args.User);
            return;
        }

        var result = TryCuffing(args.User, target, cuff.AsNullable());
        args.Handled = result;
    }

    [SubscribeLocalEvent]
    private void OnDamage(Entity<CuffableComponent> ent, ref DamageDealtEvent args)
    {
        if (_timing.ApplyingState)
            return;

        var dmgSpecifier = args.Damage.Clone();
        dmgSpecifier.ClampMin(0f);
        var damageValue = dmgSpecifier.GetTotal();

        if (damageValue <= 0f || !IsCuffed(ent.AsNullable()))
            return;

        var destroyableCuffs = new List<Entity<HandcuffComponent>>();

        foreach (var cuffsEnt in GetAllCuffs((ent, ent)))
        {
            if (!TryComp<HandcuffComponent>(cuffsEnt, out var handcuff) || handcuff.BreakOnDamageThreshold == null)
                continue;

            handcuff.DamageWhileWorn += damageValue;

            if (handcuff.DamageWhileWorn >= handcuff.BreakOnDamageThreshold)
                destroyableCuffs.Add((cuffsEnt, handcuff));
        }

        if (destroyableCuffs.Count == 0)
            return;

        foreach (var cuffsEnt in destroyableCuffs)
        {
            Uncuff(ent.AsNullable(), args.Origin, cuffsEnt.AsNullable(), false);
        }

        _popup.PopupEntity(Loc.GetString("handcuff-component-cuffs-broke"), ent, PopupType.MediumCaution);
    }

    [SubscribeLocalEvent]
    private void OnExecutionStarted(Entity<CuffableComponent> ent, ref AttemptExecutionStartEvent args)
    {
        var foundDestroyedCuffs = false;
        foreach (var cuffsEnt in GetAllCuffs(ent.AsNullable()))
        {
            if (!TryComp<HandcuffComponent>(cuffsEnt, out var handcuff))
                continue;

            if (handcuff.BreakOnDamageThreshold != null)
            {
                Uncuff(ent.AsNullable(), args.Attacker, (cuffsEnt, handcuff), false);
                foundDestroyedCuffs = true;
            }
        }

        if(!foundDestroyedCuffs)
            return;

        args.Cancelled = true;
        args.CancelledMessage = Loc.GetString("handcuff-component-cuffs-broke");
    }

    [SubscribeLocalEvent]
    private void OnCuffMeleeHit(Entity<HandcuffComponent> cuff, ref MeleeHitEvent args)
    {
        if (!args.HitEntities.Any())
            return;

        TryCuffing(args.User, args.HitEntities.First(), cuff.AsNullable());
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnAddCuffDoAfter(Entity<HandcuffComponent> cuff, ref AddCuffDoAfterEvent args)
    {
        if (args.Handled || !TryComp<CuffableComponent>(args.Args.Target, out var cuffable))
            return;

        args.Handled = true;

        var target = args.Args.Target.Value;
        var user = args.Args.User;
        if (!args.Cancelled && TryAddNewCuffs(target, user, cuff, cuffable))
        {
            cuff.Comp.Used = true;
            Dirty(cuff);
            _audio.PlayPredicted(cuff.Comp.EndCuffSound, cuff, user);

            var popupText = user == target
                ? "handcuff-component-cuff-self-observer-success-message"
                : "handcuff-component-cuff-observer-success-message";
            var popupLocalized = Loc.GetString(
                popupText,
                ("user", Identity.Name(user, EntityManager)),
                ("target", Identity.Entity(target, EntityManager))
            );
            var popupFilter = Filter.Pvs(target, entityManager: EntityManager)
                                    .RemoveWhere(e => e.AttachedEntity == target || e.AttachedEntity == user);
            _popup.PopupEntity(popupLocalized, target, popupFilter, true);

            if (target == user)
            {
                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-self-success-message"), user, user);
                _adminLog.Add(LogType.Action, LogImpact.Medium,
                    $"{ToPrettyString(user):player} has cuffed himself");
            }
            else
            {
                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-other-success-message",
                    ("otherName", Identity.Name(target, EntityManager, user))), user, user);
                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-by-other-success-message",
                    ("otherName", Identity.Name(user, EntityManager, target))), target, target);
                _adminLog.Add(LogType.Action, LogImpact.High,
                    $"{ToPrettyString(user):player} has cuffed {ToPrettyString(target):player}");
            }
        }
        else
        {
            if (target == user)
            {
                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-interrupt-self-message"), user, user);
            }
            else
            {
                // TODO Fix popup message wording
                // This message assumes that the user being handcuffed is the one that caused the handcuff to fail.

                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-interrupt-message",
                    ("targetName", Identity.Name(target, EntityManager, user))), user, user);
                _popup.PopupEntity(Loc.GetString("handcuff-component-cuff-interrupt-other-message",
                    ("otherName", Identity.Name(user, EntityManager, target)),
                    ("otherEnt", user)), target, target);
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnCuffVirtualItemDeleted(Entity<HandcuffComponent> cuff, ref VirtualItemDeletedEvent args)
    {
        Uncuff(args.User, null, cuff.AsNullable());
    }

    /// <summary>
    ///     Check the current amount of hands the owner has, and if there's less hands than active cuffs we remove some cuffs.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnHandCountChanged(Entity<CuffableComponent> ent, ref HandCountChangedEvent message)
    {
        // TODO: either don't store a container ref, or make it actually nullable.
        if (ent.Comp.Container == default!)
            return;

        var dirty = false;
        var handCount = CompOrNull<HandsComponent>(ent.Owner)?.Count ?? 0;

        while (ent.Comp.CuffedHandCount > handCount && ent.Comp.CuffedHandCount > 0)
        {
            dirty = true;

            var handcuffContainer = ent.Comp.Container;
            var handcuffEntity = handcuffContainer.ContainedEntities[^1];

            _transform.PlaceNextTo(handcuffEntity, ent.Owner);
        }

        if (dirty)
        {
            UpdateCuffState(ent);
        }
    }

    /// <summary>
    ///     Adds virtual cuff items to the user's hands.
    /// </summary>
    private void UpdateHeldItems(EntityUid uid, EntityUid handcuff, CuffableComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        // TODO we probably don't just want to use the generic virtual-item entity, and instead
        // want to add our own item, so that use-in-hand triggers an uncuff attempt and the like.

        if (!TryComp<HandsComponent>(uid, out var handsComponent))
            return;

        var freeHands = 0;
        foreach (var hand in _hands.EnumerateHands((uid, handsComponent)))
        {
            if (!_hands.TryGetHeldItem((uid, handsComponent), hand, out var held))
            {
                freeHands++;
                continue;
            }

            // Is this entity removable? (it might be an existing handcuff blocker)
            if (HasComp<UnremoveableComponent>(held))
                continue;

            _hands.DoDrop(uid, hand);
            freeHands++;
            if (freeHands == 2)
                break;
        }
        _virtualItem.TrySpawnUnremoveableVirtualItemInHand(handcuff, uid, count: 2);
    }

    /// <summary>
    /// Add a set of cuffs to an existing CuffedComponent.
    /// </summary>
    public bool TryAddNewCuffs(EntityUid target, EntityUid user, EntityUid handcuff, CuffableComponent? component = null, HandcuffComponent? cuff = null)
    {
        if (!Resolve(target, ref component) || !Resolve(handcuff, ref cuff))
            return false;

        if (!_interaction.InRangeUnobstructed(handcuff, target))
            return false;

        // if the amount of hands the target has is equal to or less than the amount of hands that are cuffed
        // don't apply the new set of cuffs
        // (how would you even end up with more cuffed hands than actual hands? either way accounting for it)
        if (TryComp<HandsComponent>(target, out var hands) && hands.Count <= component.CuffedHandCount)
            return false;

        var beforeEv = new BeforeTargetHandcuffedEvent(user);
        RaiseLocalEvent(target, ref beforeEv);

        // Success!
        _hands.TryDrop(user, handcuff);

        _container.Insert(handcuff, component.Container);

        var ev = new TargetHandcuffedEvent(user);
        RaiseLocalEvent(target, ref ev);

        var evCuffs = new CuffsAppliedEvent(target);
        RaiseLocalEvent(handcuff, ref evCuffs);

        UpdateHeldItems(target, handcuff, component);

        cuff.DamageWhileWorn = FixedPoint2.Zero;

        return true;
    }

    /// <returns>False if the target entity isn't cuffable.</returns>
    [PublicAPI]
    public bool TryCuffing(EntityUid user, Entity<CuffableComponent?> target, Entity<HandcuffComponent?> handcuff)
    {
        if (!Resolve(handcuff, ref handcuff.Comp) || !Resolve(target, ref target.Comp, false))
            return false;

        if (!TryComp<HandsComponent>(target, out var hands))
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-target-has-no-hands-error",
                ("targetName", Identity.Name(target, EntityManager, user))), user, user);
            return true;
        }

        if (target.Comp.CuffedHandCount >= hands.Count)
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-target-has-no-free-hands-error",
                ("targetName", Identity.Name(target, EntityManager, user))), user, user);
            return true;
        }

        if (!_hands.CanDrop(user, handcuff))
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-cannot-drop-cuffs", ("target", Identity.Name(target, EntityManager, user))), user, user);
            return false;
        }

        var cuffTime = handcuff.Comp.CuffTime;

        var stunEv = new CheckIncapacitatedCuffEvent();
        RaiseLocalEvent(target, ref stunEv);

        if (stunEv.Incapacitated)
            cuffTime = MathF.Max(0.1f, cuffTime - handcuff.Comp.StunBonus);

        if (HasComp<DisarmProneComponent>(target))
            cuffTime = 0.0f; // cuff them instantly.

        var doAfterEventArgs = new DoAfterArgs(EntityManager, user, cuffTime, new AddCuffDoAfterEvent(), handcuff, target, handcuff)
        {
            BreakOnMove = true,
            BreakOnWeightlessMove = false,
            BreakOnDamage = true,
            NeedHand = true,
            DistanceThreshold = 1f // shorter than default but still feels good
        };

        if (!_doAfter.TryStartDoAfter(doAfterEventArgs))
            return true;

        var popupText = user == target.Owner
            ? "handcuff-component-start-cuffing-self-observer"
            : "handcuff-component-start-cuffing-observer";
        _popup.PopupEntity(Loc.GetString(popupText,
                ("user", Identity.Name(user, EntityManager)), ("target", Identity.Entity(target, EntityManager))),
            target, Filter.Pvs(target, entityManager: EntityManager)
                .RemoveWhere(e => e.AttachedEntity == target || e.AttachedEntity == user), true);

        if (target.Owner == user)
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-target-self"), user, user);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("handcuff-component-start-cuffing-target-message",
                ("targetName", Identity.Name(target, EntityManager, user))), user, user);
            _popup.PopupEntity(Loc.GetString("handcuff-component-start-cuffing-by-other-message",
                ("otherName", Identity.Name(user, EntityManager, target))), target, target);
        }

        _audio.PlayPredicted(handcuff.Comp.StartCuffSound, handcuff, user);
        return true;
    }

    /// <summary>
    /// Checks if the target is handcuffed.
    /// </summary>
    /// /// <param name="target">The entity to be checked</param>
    /// <param name="requireFullyCuffed">when true, return false if the target is only partially cuffed (for things with more than 2 hands)</param>
    /// <returns></returns>
    public bool IsCuffed(Entity<CuffableComponent?> target, bool requireFullyCuffed = true)
    {
        if (!Resolve(target, ref target.Comp, false))
            return false;

        if (!TryComp<HandsComponent>(target, out var hands))
            return false;

        if (target.Comp.CuffedHandCount <= 0)
            return false;

        if (requireFullyCuffed && hands.Count > target.Comp.CuffedHandCount)
            return false;

        return true;
    }

    /// <inheritdoc cref="TryUncuff(Entity{CuffableComponent?},EntityUid,Entity{HandcuffComponent?})"/>
    [PublicAPI]
    public void TryUncuff(Entity<CuffableComponent?> target, EntityUid user)
    {
        if (!TryGetLastCuff(target, out var cuff))
            return;

        TryUncuff(target, user, cuff.Value);
    }

    /// <summary>
    /// Attempt to uncuff a cuffed entity. Can be called by the cuffed entity, or another entity trying to help uncuff them.
    /// If the uncuffing succeeds, the cuffs will drop on the floor.
    /// </summary>
    /// <param name="target">The entity we're trying to remove cuffs from.</param>
    /// <param name="user">The entity doing the cuffing.</param>
    /// <param name="cuff">The handcuff entity we're attempting to remove.</param>
    [PublicAPI]
    public void TryUncuff(Entity<CuffableComponent?> target, EntityUid user, Entity<HandcuffComponent?> cuff)
    {
        if (!Resolve(target, ref target.Comp) || !Resolve(cuff, ref cuff.Comp))
            return;

        var isOwner = user == target.Owner;

        if (!target.Comp.Container.ContainedEntities.Contains(cuff))
            Log.Warning("A user is trying to remove handcuffs that aren't in the owner's container. This should never happen!");

        var attempt = new UncuffAttemptEvent(user, target);
        RaiseLocalEvent(user, ref attempt, true);

        if (attempt.Cancelled)
        {
            return;
        }

        if (!isOwner && !_interaction.InRangeUnobstructed(user, target.Owner))
        {
            _popup.PopupEntity(Loc.GetString("cuffable-component-cannot-remove-cuffs-too-far-message"), user, user);
            return;
        }

        var ev = new ModifyUncuffDurationEvent(user, target, isOwner ? cuff.Comp.BreakoutTime : cuff.Comp.UncuffTime);
        RaiseLocalEvent(user, ref ev);
        var uncuffTime = ev.Duration;

        if (isOwner)
        {
            if (!_delay.TryResetDelay(cuff.Owner, true))
                return;
        }

        var doAfterEventArgs = new DoAfterArgs(EntityManager, user, uncuffTime, new UnCuffDoAfterEvent(), target, target, cuff)
        {
            BreakOnMove = true,
            BreakOnWeightlessMove = false,
            BreakOnDamage = true,
            NeedHand = true,
            RequireCanInteract = false, // Trust in UncuffAttemptEvent
            DistanceThreshold = 1f // shorter than default but still feels good
        };

        if (!_doAfter.TryStartDoAfter(doAfterEventArgs))
            return;

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):player} is trying to uncuff {ToPrettyString(target):subject}");

        var popupText = user == target.Owner
            ? "cuffable-component-start-uncuffing-self-observer"
            : "cuffable-component-start-uncuffing-observer";
        _popup.PopupEntity(
            Loc.GetString(popupText,
                ("user", Identity.Name(user, EntityManager)),
                ("target", Identity.Entity(target, EntityManager))),
            target,
            Filter.Pvs(target, entityManager: EntityManager)
                .RemoveWhere(e => e.AttachedEntity == target || e.AttachedEntity == user),
            true);

        if (isOwner)
        {
            _popup.PopupEntity(Loc.GetString("cuffable-component-start-uncuffing-self"), user, user);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("cuffable-component-start-uncuffing-target-message",
                    ("targetName", Identity.Name(target, EntityManager, user))),
                user,
                user);
            _popup.PopupEntity(Loc.GetString("cuffable-component-start-uncuffing-by-other-message",
                    ("otherName", Identity.Name(user, EntityManager, target))),
                target,
                target);
        }

        _audio.PlayPredicted(isOwner ? cuff.Comp.StartBreakoutSound : cuff.Comp.StartUncuffSound, target, user);
    }

    /// <summary>
    /// Attempts to uncuff the target and place the cuffs in the hands of the user, if possible.
    /// </summary>
    /// <param name="target">The target to uncuff.</param>
    /// <param name="user">The user who is uncuffing the target.</param>
    /// <param name="cuffsToRemove">The cuffs that are being removed from the target.</param>
    /// <param name="allowDisarm">If true, the uncuff is able to disarm the target, should the user be in harm mode.</param>
    [PublicAPI]
    public void Uncuff(Entity<CuffableComponent?> target, EntityUid? user, Entity<HandcuffComponent?> cuffsToRemove, bool allowDisarm = true)
    {
        if (!Resolve(target, ref target.Comp) || !Resolve(cuffsToRemove, ref cuffsToRemove.Comp))
            return;

        if (!cuffsToRemove.Comp.Used || cuffsToRemove.Comp.Removing || TerminatingOrDeleted(cuffsToRemove) || TerminatingOrDeleted(target))
            return;

        if (user != null)
        {
            var attempt = new UncuffAttemptEvent(user.Value, target);
            RaiseLocalEvent(user.Value, ref attempt);
            if (attempt.Cancelled)
                return;
        }

        cuffsToRemove.Comp.Removing = true;
        cuffsToRemove.Comp.Used = false;
        _audio.PlayPredicted(cuffsToRemove.Comp.EndUncuffSound, target, user);

        _container.Remove(cuffsToRemove.Owner, target.Comp.Container);

        if (cuffsToRemove.Comp.BreakOnRemove)
        {
            QueueDel(cuffsToRemove);
            var trash = PredictedSpawnAtPosition(cuffsToRemove.Comp.BrokenPrototype, Transform(cuffsToRemove).Coordinates);
            _hands.PickupOrDrop(user, trash);
        }
        else
        {
            _hands.PickupOrDrop(user, cuffsToRemove);
        }

        var shoved = false;
        // if combat mode is on, shove the person.
        if (allowDisarm && _combatMode.IsInCombatMode(user) && target != user && user != null)
        {
            var eventArgs = new DisarmedEvent(target, user.Value, 1f);
            RaiseLocalEvent(target, ref eventArgs);
            shoved = true;
        }

        if (target.Comp.CuffedHandCount == 0)
        {
            if (user != null)
            {
                if (shoved)
                {
                    _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-push-success-message",
                            ("otherName", Identity.Name(user.Value, EntityManager, user))),
                        user.Value,
                        user.Value);
                }
                else
                {
                    _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-success-message"), user.Value, user.Value);
                }
            }

            if (target != user && user != null)
            {
                _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-by-other-success-message",
                    ("otherName", Identity.Name(user.Value, EntityManager, user))), target, target);
                _adminLog.Add(LogType.Action, LogImpact.High,
                    $"{ToPrettyString(user):player} has successfully uncuffed {ToPrettyString(target):player}");
            }
            else
            {
                _adminLog.Add(LogType.Action, LogImpact.High,
                    $"{ToPrettyString(user):player} has successfully uncuffed themselves");
            }
        }
        else if (user != null)
        {
            if (user != target)
            {
                _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-partial-success-message",
                    ("cuffedHandCount", target.Comp.CuffedHandCount),
                    ("otherName", Identity.Name(user.Value, EntityManager, user.Value))), user.Value, user.Value);
                _popup.PopupEntity(Loc.GetString(
                    "cuffable-component-remove-cuffs-by-other-partial-success-message",
                    ("otherName", Identity.Name(user.Value, EntityManager, user.Value)),
                    ("cuffedHandCount", target.Comp.CuffedHandCount)), target, target);
            }
            else
            {
                _popup.PopupEntity(Loc.GetString("cuffable-component-remove-cuffs-partial-success-message",
                    ("cuffedHandCount", target.Comp.CuffedHandCount)), user.Value, user.Value);
            }
        }
        cuffsToRemove.Comp.Removing = false;
        Dirty(cuffsToRemove);
    }

    #region ActionBlocker

    private void CheckAct(EntityUid uid, CuffableComponent component, CancellableEntityEventArgs args)
    {
        if (!component.CanStillInteract)
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnEquipAttempt(Entity<CuffableComponent> ent, ref IsEquippingAttemptEvent args)
    {
        // is this a self-equip, or are they being stripped?
        if (args.User == ent.Owner)
            CheckAct(ent.Owner, ent.Comp, args);
    }

    [SubscribeLocalEvent]
    private void OnUnequipAttempt(Entity<CuffableComponent> ent, ref IsUnequippingAttemptEvent args)
    {
        // is this a self-equip, or are they being stripped?
        if (args.User == ent.Owner)
            CheckAct(ent.Owner, ent.Comp, args);
    }

    #endregion

    /// <summary>
    /// Tries to get a list of all the handcuffs stored in an entity's <see cref="CuffableComponent"/>.
    /// </summary>
    /// <param name="entity">The cuffable entity in question.</param>
    /// <param name="cuffs">A list of cuffs if it exists.</param>
    /// <returns>True if a list of cuffs with cuffs exists. False if no list exists or if it is empty.</returns>
    public bool TryGetAllCuffs(Entity<CuffableComponent?> entity, out IReadOnlyList<EntityUid> cuffs)
    {
        cuffs = GetAllCuffs(entity);

        return cuffs.Count > 0;
    }

    /// <summary>
    /// Tries to get a list of all the handcuffs stored in an entity's <see cref="CuffableComponent"/>.
    /// </summary>
    /// <param name="entity">The cuffable entity in question.</param>
    /// <returns>A list of cuffs if it exists, or an empty list if there are no cuffs/no component.</returns>
    public IReadOnlyList<EntityUid> GetAllCuffs(Entity<CuffableComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return [];

        return entity.Comp.Container.ContainedEntities;
    }

    /// <summary>
    /// Tries to get the most recently added pair of handcuffs added to an entity with <see cref="CuffableComponent"/>.
    /// </summary>
    /// <param name="entity">The cuffable entity in question.</param>
    /// <param name="cuff">The most recently added cuff.</param>
    /// <returns>Returns true if a cuff exists and false if one doesn't.</returns>
    public bool TryGetLastCuff(Entity<CuffableComponent?> entity, [NotNullWhen(true)] out EntityUid? cuff)
    {
        cuff = GetLastCuffOrNull(entity);

        return cuff != null;
    }

    /// <summary>
    /// Tries to get the most recently added pair of handcuffs added to an entity with <see cref="CuffableComponent"/>.
    /// </summary>
    /// <param name="entity">The cuffable entity in question.</param>
    /// <returns>The most recently added cuff or null if none exists.</returns>
    public EntityUid? GetLastCuffOrNull(Entity<CuffableComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        return entity.Comp.Container.ContainedEntities.Count == 0 ? null : entity.Comp.Container.ContainedEntities.Last();
    }
}

[Serializable, NetSerializable]
public sealed partial class UnCuffDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class AddCuffDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on the target before they get handcuffed.
/// Relayed to their held items.
/// </summary>
[ByRefEvent]
public record struct BeforeTargetHandcuffedEvent(EntityUid User) : IInventoryRelayEvent
{
    /// <summary>
    /// All slots to relay to
    /// </summary>
    public SlotFlags TargetSlots { get; set; }
}

/// <summary>
/// Raised on the target when they get handcuffed.
/// Relayed to their held items.
/// </summary>
[ByRefEvent]
public record struct TargetHandcuffedEvent(EntityUid User) : IInventoryRelayEvent
{
    /// <summary>
    /// All slots to relay to
    /// </summary>
    public SlotFlags TargetSlots { get; set; }
}

/// <summary>
/// Raised on the entity being cuffed to determine if their cuffing doafter should get a stuncuff timer reduction.
/// </summary>
/// <seealso cref="HandcuffComponent.StunBonus"/>
[ByRefEvent]
public record struct CheckIncapacitatedCuffEvent(bool Incapacitated);

/// <summary>
/// Raised on the cuffs when they are applied.
/// </summary>
[ByRefEvent]
public record struct CuffsAppliedEvent(EntityUid Target);

/// <summary>
/// Raised on the cuffs when they are removed.
/// </summary>
[ByRefEvent]
public record struct CuffsRemovedEvent(EntityUid Target);
