using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Changeling.Components;
using Content.Shared.Cloning;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Storage;
using Content.Shared.Store.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.Changeling.Systems;

public sealed partial class ChangelingTransformSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCloningSystem _cloning = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private SharedChangelingIdentitySystem _changelingIdentity = default!;

    private const string ChangelingBuiXmlGeneratedName = "ChangelingTransformBoundUserInterface";
    /// <summary>
    /// Key used with <see cref="ApplyIdentity"/> for the changeling's transformation ability;
    /// </summary>
    public readonly string ChangelingTransformationKey = "changelingTransformation";
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChangelingTransformComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ChangelingTransformComponent, ChangelingTransformActionEvent>(OnTransformAction);
        SubscribeLocalEvent<ChangelingTransformComponent, ChangelingTransformIdentitySelectMessage>(OnTransformSelected);
        SubscribeLocalEvent<ChangelingTransformComponent, ChangelingTransformIdentityDropMessage>(OnTransformDrop);
        SubscribeLocalEvent<ChangelingTransformComponent, ChangelingTransformDoAfterEvent>(OnSuccessfulTransform);
        SubscribeLocalEvent<ChangelingTransformComponent, ComponentShutdown>(OnShutdown);

        // Components that need special handling outside of cloning.
        SubscribeLocalEvent<StorageComponent, BeforeChangelingTransformEvent>(StorageBeforeTransform);
    }

    private void OnMapInit(Entity<ChangelingTransformComponent> ent, ref MapInitEvent init)
    {
        _actions.AddAction(ent, ref ent.Comp.ChangelingTransformActionEntity, ent.Comp.ChangelingTransformAction);

        var userInterfaceComp = EnsureComp<UserInterfaceComponent>(ent);
        _ui.SetUi((ent, userInterfaceComp), ChangelingTransformUiKey.Key, new InterfaceData(ChangelingBuiXmlGeneratedName));
    }

    private void OnShutdown(Entity<ChangelingTransformComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ChangelingTransformActionEntity != null)
        {
            _actions.RemoveAction(ent.Owner, ent.Comp.ChangelingTransformActionEntity);
        }
    }

    private void OnTransformAction(Entity<ChangelingTransformComponent> ent,
        ref ChangelingTransformActionEvent args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var userInterfaceComp))
            return;

        if (!HasComp<ChangelingIdentityComponent>(ent))
            return;

        if (!_ui.IsUiOpen((ent, userInterfaceComp), ChangelingTransformUiKey.Key, args.Performer))
        {
            _ui.OpenUi((ent, userInterfaceComp), ChangelingTransformUiKey.Key, args.Performer);
        } //TODO: Can add a Else here with TransformInto and CloseUI to make a quick switch,
          // issue right now is that Radials cover the Action buttons so clicking the action closes the UI (due to clicking off a radial causing it to close, even with UI)
          // but pressing the number does.
    }

    private void OnTransformSelected(Entity<ChangelingTransformComponent> ent,
        ref ChangelingTransformIdentitySelectMessage args)
    {
        if (!TryGetEntity(args.TargetIdentity, out var targetIdentity))
            return;

        if (!TryComp<ChangelingIdentityComponent>(ent, out var identity))
            return;

        // Checks if another identity effect is overwriting changelinghood. If it is, we allow re-transforming into the same identity
        var isCurrentIdentity = true;
        if (TryComp<ChangelingTransformedComponent>(ent.Owner, out var comp))
        {
            isCurrentIdentity = comp.CurrentKey == ChangelingTransformationKey;
            // also check if the priority is stronger
            if (comp.CurrentPriority > ent.Comp.TransformationIdentityPriority)
            {
                _popup.PopupEntity(Loc.GetString("changeling-transform-failed-priority"), ent.Owner, ent.Owner, PopupType.LargeCaution);
                return;
            }
        }

        if (identity.CurrentIdentity == targetIdentity && isCurrentIdentity)
            return; // don't transform into ourselves

        if (!_changelingIdentity.TryGetDataFromIdentity((ent.Owner, identity), targetIdentity.Value, out _))
            return; // this identity does not belong to this player

        // check for things which could prevent us from transforming
        var evA = new ChangelingAttemptTransformEvent(false, null, targetIdentity.Value);
        RaiseLocalEvent(ent.Owner, ref evA);

        if (evA.Cancelled)
        {
            if (evA.Reason != null)
                _popup.PopupEntity(evA.Reason, ent.Owner, ent.Owner, PopupType.Large);

            return;
        }

        var evB = new ChangelingAttemptTransformIntoEvent(false, null, ent.Owner);
        RaiseLocalEvent(targetIdentity.Value, ref evB);

        if (evB.Cancelled)
        {
            if (evB.Reason != null)
                _popup.PopupEntity(evB.Reason, ent.Owner, ent.Owner, PopupType.Large);

            return;
        }

        TransformInto(ent.AsNullable(), targetIdentity.Value);
    }

    private void OnTransformDrop(Entity<ChangelingTransformComponent> ent,
        ref ChangelingTransformIdentityDropMessage args)
    {
        if (!TryGetEntity(args.TargetIdentity, out var targetIdentity))
            return;

        if (!TryComp<ChangelingIdentityComponent>(ent, out var identity))
            return;

        if (!ent.Comp.ManualDrop)
            return; // can't drop identities in this mode

        if (identity.CurrentIdentity == targetIdentity)
            return; // don't drop our current identity

        if (HasComp<ChangelingUnremovableIdentityComponent>(targetIdentity.Value))
            return; // can't drop the horror form

        if (!_changelingIdentity.TryGetDataFromIdentity((ent.Owner, identity), targetIdentity.Value, out _))
            return; // this identity does not belong to this player

        _popup.PopupEntity(Loc.GetString("changeling-transform-bui-drop-identity-entity-popup", ("entity", targetIdentity.Value)), ent.Owner, ent.Owner, PopupType.Large);
        _changelingIdentity.DropStoredIdentity(ent.Owner, targetIdentity.Value);
    }

    /// <summary>
    /// Transform the changeling into another identity.
    /// This can be any cloneable humanoid and doesn't have to be stored in the ChangelingIdentityComponent,
    /// so make sure to validate the target before.
    /// Calls <see cref="TransformIntoNow"/> after a doafter.
    /// </summary>
    public void TransformInto(Entity<ChangelingTransformComponent?> ent, EntityUid targetIdentity)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        if (HasComp<ChangelingHorrorComponent>(targetIdentity))
        {
            // the horror transformation is instantaneous
            TransformIntoNow((ent.Owner, ent.Comp), targetIdentity);
            return;
        }

        var selfMessage = Loc.GetString("changeling-transform-attempt-self", ("user", Identity.Entity(ent.Owner, EntityManager)));
        var othersMessage = Loc.GetString("changeling-transform-attempt-others", ("user", Identity.Entity(ent.Owner, EntityManager)));
        _popup.PopupEntity(
            selfMessage,
            othersMessage,
            ent,
            ent,
            PopupType.MediumCaution);

        if (_net.IsServer)
        {
            ent.Comp.CurrentTransformSound = _audio.Stop(ent.Comp.CurrentTransformSound); // cancel any previous sounds first
            ent.Comp.CurrentTransformSound = _audio.PlayPvs(ent.Comp.TransformAttemptNoise, ent)?.Entity;
        }

        if (TryComp<ChangelingStoredIdentityComponent>(targetIdentity, out var storedIdentity) && storedIdentity.OriginalSession != null)
            _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):player} begun an attempt to transform into \"{Name(targetIdentity)}\" ({storedIdentity.OriginalSession:player}) ");
        else
            _adminLogger.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):player} begun an attempt to transform into \"{Name(targetIdentity)}\"");

        _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            ent,
            ent.Comp.TransformWindup,
            new ChangelingTransformDoAfterEvent(),
            ent,
            target: targetIdentity)
        {
            DuplicateCondition = DuplicateConditions.None,
            RequireCanInteract = false,
            DistanceThreshold = null,
            ExamineText = ent.Comp.TransformExamine == null ? null : Loc.GetString(ent.Comp.TransformExamine, ("user", Identity.Entity(ent, EntityManager)))
        });
    }


    private void OnSuccessfulTransform(Entity<ChangelingTransformComponent> ent,
        ref ChangelingTransformDoAfterEvent args)
    {
        args.Handled = true;

        if (args.Cancelled)
        {
            // Only stop the sound if we finish transforming successfully.
            ent.Comp.CurrentTransformSound = _audio.Stop(ent.Comp.CurrentTransformSound);
            return;
        }

        ent.Comp.CurrentTransformSound = null;

        if (args.Target is not { } targetIdentity)
            return;

        // Transform the entity
        TransformIntoNow(ent, targetIdentity);
    }

    /// <summary>
    /// Transforms the changeling into the given identity, but without doafters or popups. Keep in mind they still need a ChangelingTransformComponent.
    /// </summary>
    public void TransformIntoNow(Entity<ChangelingTransformComponent> ent, EntityUid targetIdentity)
    {
        // it is extremely unlikely that this component isn't present, but, oh well...
        if (TryComp<ChangelingTransformedComponent>(ent, out var transformed))
        {
            var t = GetIdentityTuple((ent.Owner, transformed));
            if (t.priority > ent.Comp.TransformationIdentityPriority)
            {
                _popup.PopupEntity(Loc.GetString("changeling-transform-failed-priority"), ent.Owner, ent.Owner, PopupType.LargeCaution);
                return;
            }

        }

        // here be dragons - this adds the identity onto the stack
        ApplyIdentity(ent, targetIdentity, ent.Comp.TransformationIdentityPriority, ChangelingTransformationKey);


        EntityUid? oldIdentity = null;
        if (TryComp<ChangelingIdentityComponent>(ent, out var identity)) // in case we ever get changelings that don't store identities
        {
            oldIdentity = identity.CurrentIdentity;
            identity.CurrentIdentity = targetIdentity;
            Dirty(ent.Owner, identity);
        }

        if (oldIdentity != null && !ent.Comp.ManualDrop)
            _changelingIdentity.DropStoredIdentity(ent.Owner, oldIdentity.Value);

    }

    private void StorageBeforeTransform(Entity<StorageComponent> ent, ref BeforeChangelingTransformEvent args)
    {
        if (HasComp<StorageComponent>(args.StoredIdentity))
            return; // If we have a storage component and the target has one as well, then do nothing.

        // If the target identity does not have a storage anymore, drop all items inside our storage so that they don't become unreachable.
        _container.EmptyContainer(ent.Comp.Container);
    }

    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<ChangelingTransformedStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        // so that things do not explode due to net shenanigans
        if (!_gameTiming.ApplyingState)
        {
            var entt = ent.Comp.Entity;
            if (ent.Comp.EntityPrototype != null)
                entt = Spawn(ent.Comp.EntityPrototype);

            if (entt != null)
                ApplyIdentity(args.Target, (EntityUid)entt, ent.Comp.Priority, ent.Comp.Key);

            if (ent.Comp.EntityPrototype != null)
                QueueDel(entt);
        }
    }

    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<ChangelingTransformedStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        // so that things do not explode due to net shenanigans
        if (!_gameTiming.ApplyingState)
        {
            RemoveIdentity(args.Target, ent.Comp.Key);
        }
    }

    #region Transformation API
    /// <summary>
    /// Applies a transformation to an (humanoid) entity. This works both on changelings and on non changelings, and it needs no prior setup on the user's part (necessary components will be added).
    /// </summary>
    /// <param name="ent">The entity you are transforming</param>
    /// <param name="target">The entity you are transforming it into. It will be cloned and the clone will be stored in lingspace.</param>
    /// <param name="priority">The priority. A higher priority will overwrite a lower priority; the 0 priority is the value of an entity's original appearance. However: a newly added transformation will override one that was added right before but has a lower priority.</param>
    /// <param name="key">The transformation's key, that is used to keep track of transformation types. Should be unique per transformation type, as multiple transformations of the same key will never be kept.</param>
    public void ApplyIdentity(EntityUid ent, EntityUid target, int priority, string key)
    {
        // yeah no
        if (_net.IsClient)
            return;

        if (key == ChangelingTransformedComponent.OriginalKey)
        {
            Log.Warning("do not use the original transformation key");
            return;
        }

        var hadComp = EnsureComp<ChangelingTransformedComponent>(ent, out var comp);
        if (!hadComp)
        {
            // need to save the original identity to a paused map
            var selfClone = _changelingIdentity.CloneToPausedMap(comp.IdentityCloningSettings, ent);
            if (selfClone == null)
                return; // this shouldn't happen...

            comp.CurrentTransformation = selfClone;
            comp.Transformations.Add(((EntityUid)selfClone, ChangelingTransformedComponent.OriginalKey, 0));
        }

        // save the identity
        var clone = _changelingIdentity.CloneToPausedMap(comp.IdentityCloningSettings, target);
        if (clone == null)
            return;

        var had = false;
        // check if we already have this transformation
        for (var i = 0; i < comp.Transformations.Count(); i++)
        {
            var tuple = comp.Transformations[i];
            if (tuple.key == key)
            {
                // we do: update it
                tuple.priority = priority;
                QueueDel(tuple.ent);
                tuple.ent = (EntityUid)clone;
                had = true;
                // because tuples are evil
                comp.Transformations[i] = tuple;
            }
        }

        // we didn't update a key so we have to add it
        if (!had)
            comp.Transformations.Add(((EntityUid)clone, key, priority));

        // next we sort by priority - if they have the same priority, the one with the current key is considered higher priority
        // a positive value means that a is bigger than b; a value of 0 means they are equal; a negative value means b is bigger than a
        comp.Transformations.Sort((a, b) => a.priority == b.priority ? (a.key == key ? 1 : (b.key == key ? -1 : 0)) : a.priority.CompareTo(b.priority));

        // finally we apply the transformation. This also sets the current identity
        RefreshTransformation((ent, comp));
        Dirty<ChangelingTransformedComponent>((ent, comp));
    }

    /// <summary>
    ///  Removes a transformation from the changeling (or non changeling).
    /// </summary>
    /// <param name="ent">The changeling</param>
    /// <param name="key">The transformation's key. See <see cref="ApplyIdentity"/></param>
    public void RemoveIdentity(Entity<ChangelingTransformedComponent?> ent, string key)
    {
        if (_net.IsClient)
            return;

        if (key == ChangelingTransformedComponent.OriginalKey)
        {
            Log.Warning("do not use the original transformation key");
            return;
        }

        if (!Resolve(ent, ref ent.Comp))
            return; // comp aint there so no need to remove stuff

        var removed = false;

        // remove the identity that matches the key - there's no need to sort afterwards because a sorted list will remain sorted if an element is deleted
        for (var i = 0; i < ent.Comp.Transformations.Count(); i++)
        {
            var tuple = ent.Comp.Transformations[i];
            if (tuple.key == key)
            {
                ent.Comp.Transformations.RemoveAt(i);
                QueueDel(tuple.ent);
                removed = true;
                // we can break since keys should be unique
                break;
            }
        }

        // if nothing happened
        if (!removed)
            return;

        // transform the entity & set the current identity
        RefreshTransformation(ent);
        Dirty<ChangelingTransformedComponent>((ent, ent.Comp));

        // check if we can remove the component
        if (ent.Comp.Transformations.Count() == 1)
        {
            QueueDel(ent.Comp.Transformations[0].ent);
            if (ent.Comp.Transformations[0].key != ChangelingTransformedComponent.OriginalKey)
            {
                // this shouldn't happen (since the last identity should always be the original one) so we throw a warning
                Log.Warning($"Last transformation key of entity {Name(ent.Owner)} was \"{ent.Comp.Transformations[0].key}\" instead of \"{ChangelingTransformedComponent.OriginalKey}\"");
            }
            RemCompDeferred<ChangelingTransformedComponent>(ent);
        }
    }

    /// <summary>
    /// Returns the current transformation with the highest priority. `ent` will always be null on the client.
    /// </summary>
    public (EntityUid? ent, string key, int priority) GetIdentityTuple(Entity<ChangelingTransformedComponent> ent)
    {
        var index = ent.Comp.Transformations.Count() - 1;
        if (_net.IsClient)
            return (null, ent.Comp.CurrentKey, ent.Comp.CurrentPriority);

        return ((EntityUid?)ent.Comp.Transformations[index].ent, ent.Comp.Transformations[index].key, ent.Comp.Transformations[index].priority);
    }

    #endregion
    #region Magic Transformation Code
    /// <summary>
    /// Applies its highest-priority transformation to the changeling.
    /// </summary>
    private void RefreshTransformation(Entity<ChangelingTransformedComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        if (ent.Comp.Transformations.Count() == 0)
            return;

        var index = ent.Comp.Transformations.Count() - 1;
        var target = ent.Comp.Transformations[index].ent;
        var oldIdentity = ent.Comp.CurrentTransformation;

        // shouldn't work like that at that stage
        if (oldIdentity == null)
            return;

        if (target == ent.Comp.CurrentTransformation)
            return; // already the same

        ent.Comp.CurrentTransformation = target;
        ent.Comp.CurrentKey = ent.Comp.Transformations[index].key;
        ent.Comp.CurrentPriority = ent.Comp.Transformations[index].priority;

        if (!ProtoMan.Resolve(ent.Comp.IdentityCloningSettings, out var settings))
            return;

        var beforeTransformEvent = new BeforeChangelingTransformEvent(target);
        RaiseLocalEvent(ent.Owner, beforeTransformEvent);

        _visualBody.CopyAppearanceFrom(target, ent.Owner);
        _cloning.CloneComponents(target, ent.Owner, settings);

        if (settings.CopyStatusEffects)
            _cloning.CopyStatusEffects(target, ent.Owner, settings.StatusEffectWhitelist, settings.StatusEffectBlacklist);

        _adminLogger.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent.Owner):player} successfully transformed into \"{Name(target)}\"");

        _metaData.SetEntityName(ent, Name(target), raiseEvents: false); // Don't raise events because we don't want to rename the ID card.
        _metaData.SetEntityDescription(ent, Description(target));
        _identity.QueueIdentityUpdate(ent); // We have to manually refresh the identity because we did not raise events.

        Dirty(ent);

        var afterTransformEvent = new AfterChangelingTransformEvent(target, oldIdentity);
        RaiseLocalEvent(ent.Owner, afterTransformEvent);
    }

    [SubscribeLocalEvent]
    private void OnTransformedShutdown(Entity<ChangelingTransformedComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        // if it has transformations beyond the original transformation
        if (ent.Comp.Transformations.Count() > 1)
            // a tiny bit of linq to remove lingspace entities
            ent.Comp.Transformations.RemoveAll((k) =>{
                var remove = k.key != ChangelingTransformedComponent.OriginalKey;
                if (remove)
                {
                    QueueDel(k.ent);
                }
                return remove;
            });

        // if its being deleted we dont have to do that
        if (!TerminatingOrDeleted(ent))
            RefreshTransformation((ent, ent.Comp));

        // remove the final entity
        if (ent.Comp.Transformations.Count() > 0)
            QueueDel(ent.Comp.Transformations[0].ent);
    }
    #endregion
}
