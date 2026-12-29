using System.Numerics;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Foldable;
using Content.Shared.Interaction;
using Content.Shared.NameIdentifier;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared.Salvage.Fulton;

/// <summary>
/// Provides extraction devices that teleports the attached entity after <see cref="FultonDuration"/> elapses to the linked beacon.
/// </summary>
public abstract partial class FultonSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private FoldableSystem _foldable = default!;
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;

    protected static readonly EntProtoId EffectProto = "FultonEffect";
    protected static readonly Vector2 EffectOffset = Vector2.Zero;

    #region Subscriptions

    [SubscribeLocalEvent]
    private void OnFultonContainerInserted(Entity<FultonedComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        RemCompDeferred(ent, ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnFultonedExamine(Entity<FultonedComponent> ent, ref ExaminedEvent args)
    {
        var remaining = ent.Comp.NextFulton + _metadata.GetPauseTime(ent) - Timing.CurTime;
        var text = Loc.GetString("fulton-examine", ("time", $"{remaining.TotalSeconds:0}"));

        args.PushText(text);
    }

    [SubscribeLocalEvent]
    private void OnFultonExamine(Entity<FultonComponent> ent, ref ExaminedEvent args)
    {
        if (TryComp<NameIdentifierComponent>(ent.Comp.Beacon, out var nameIdentifier))
            args.PushText(Loc.GetString("fulton-stack-examine", ("beacon", nameIdentifier.FullIdentifier)));
    }

    [SubscribeLocalEvent]
    private void OnFultonedGetVerbs(Entity<FultonedComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        args.Verbs.Add(new InteractionVerb()
        {
            Text = Loc.GetString("fulton-remove"),
            Act = () =>
            {
                Unfulton(ent.AsNullable());
            }
        });
    }

    [SubscribeLocalEvent]
    private void OnFultonDoAfter(FultonedDoAfterEvent args)
    {
        if (args.Cancelled || args.Target == null || !TryComp<FultonComponent>(args.Used, out var fulton))
            return;

        if (!_stack.TryUse(args.Used.Value, 1))
        {
            return;
        }

        var fultoned = AddComp<FultonedComponent>(args.Target.Value);
        fultoned.Beacon = fulton.Beacon;
        fultoned.NextFulton = Timing.CurTime + fulton.FultonDuration;
        fultoned.FultonDuration = fulton.FultonDuration;
        fultoned.Removable = fulton.Removeable;
        UpdateAppearance(args.Target.Value, fultoned);
        Dirty(args.Target.Value, fultoned);
        Audio.PlayPredicted(fulton.FultonSound, args.Target.Value, args.User);
    }

    [SubscribeLocalEvent]
    private void OnFultonInteract(Entity<FultonComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Target == null || args.Handled || !args.CanReach)
            return;

        if (TryComp<FultonBeaconComponent>(args.Target, out var beacon))
        {
            if (!_foldable.IsFolded(args.Target.Value))
            {
                ent.Comp.Beacon = args.Target.Value;
                Audio.PlayPredicted(beacon.LinkSound, ent, args.User);
                _popup.PopupEntity(Loc.GetString("fulton-linked"), ent, args.User);
            }
            else
            {
                ent.Comp.Beacon = EntityUid.Invalid;
                _popup.PopupEntity(Loc.GetString("fulton-folded"), ent, args.User);
            }

            return;
        }

        if (Deleted(ent.Comp.Beacon))
        {
            _popup.PopupEntity(Loc.GetString("fulton-not-found"), ent, args.User);
            return;
        }

        if (!CanApplyFulton(args.Target.Value, ent.Comp))
        {
            _popup.PopupEntity(Loc.GetString("fulton-invalid"), ent, args.User);
            return;
        }

        if (HasComp<FultonedComponent>(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("fulton-fultoned"), ent, args.User);
            return;
        }

        args.Handled = true;

        var ev = new FultonedDoAfterEvent();
        _doAfter.TryStartDoAfter(
            new DoAfterArgs(EntityManager, args.User, ent.Comp.ApplyFultonDuration, ev, args.Target, args.Target, args.Used)
            {
                MovementThreshold = 0.5f,
                BreakOnMove = true,
                Broadcast = true,
                NeedHand = true,
            });
    }

    [SubscribeLocalEvent]
    private void OnFultonSplit(Entity<FultonedComponent> ent, ref StackSplitEvent args)
    {
        var newFulton = EnsureComp<FultonComponent>(args.NewId);
        newFulton.Beacon = ent.Comp.Beacon;
        Dirty(args.NewId, newFulton);
    }

    #endregion

    #region Methods

    private void Unfulton(Entity<FultonedComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false) || !ent.Comp.Removable)
            return;

        RemCompDeferred(ent, ent.Comp);
    }

    private bool CanApplyFulton(EntityUid targetUid, FultonComponent component)
    {
        if (!CanFulton(targetUid))
            return false;

        if (_whitelistSystem.IsWhitelistFailOrNull(component.Whitelist, targetUid))
            return false;

        return true;
    }

    protected bool CanFulton(EntityUid uid)
    {
        var xform = Transform(uid);

        if (xform.Anchored)
            return false;

        // Shouldn't need recursive container checks I think.
        if (Container.IsEntityInContainer(uid))
            return false;

        return true;
    }

    protected virtual void UpdateAppearance(EntityUid uid, FultonedComponent fultoned)
    {
    }

    #endregion

    #region Events

    [Serializable, NetSerializable]
    private sealed partial class FultonedDoAfterEvent : SimpleDoAfterEvent
    {
    }

    // Animations aren't really good for networking hence this.
    /// <summary>
    /// Tells clients to play the fulton animation.
    /// </summary>
    [Serializable, NetSerializable]
    protected sealed class FultonAnimationMessage : EntityEventArgs
    {
        public NetEntity Entity;
        public NetCoordinates Coordinates;
    }

    #endregion
}
