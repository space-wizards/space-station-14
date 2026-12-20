using Content.Client.Interactable.Components;
using Content.Client.Graphics;
using Content.Shared.Rockhill;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Stealth;

public sealed partial class ClientStealthSystem : StealthSystem
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Stealth";
    private static readonly ProtoId<ShaderPrototype> SilhouetteShader = "RockhillOwnerSilhouette";

    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IPlayerManager _players = default!;

    [Dependency] private IGameTiming _timing = default!;

    private EntityUid? _fadingOwner;
    private TimeSpan _fadeStarted;
    private float _fadeFrom = 1f;
    private float _fadeTo = 1f;
    private float _fadeSeconds;

    private ShaderInstance _shader = default!;
    private ShaderInstance _silhouette = default!;

    public override void Initialize()
    {
        base.Initialize();

        _shader = ProtoMan.Index(Shader).InstanceUnique();
        _silhouette = ProtoMan.Index(SilhouetteShader).InstanceUnique();
    }

    private void SetShader(Entity<InStealthComponent?, SpriteComponent?> ent, bool enabled)
    {
        if (!Resolve(ent, ref ent.Comp1, ref ent.Comp2, false))
            return;

        _sprite.SetColor((ent, ent.Comp2), Color.White);
        if (enabled)
        {
            RefreshShader(ent.Owner);
        }
        else
        {
            if (_fadingOwner != ent.Owner)
                _sprite.RemovePostShader((ent, ent.Comp2), ContentPostShaderIds.Stealth);
        }

        if (enabled)
        {
            if (HasComp<InteractionOutlineComponent>(ent))
                ent.Comp1.HadOutline |= RemCompDeferred<InteractionOutlineComponent>(ent);
        }
        else if (ent.Comp1.HadOutline && !TerminatingOrDeleted(ent))
        {
            EnsureComp<InteractionOutlineComponent>(ent);
            ent.Comp1.HadOutline = false;
        }
    }

    private void RefreshShader(EntityUid uid, bool? attached = null)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        var isLocal = attached ?? _players.LocalEntity == uid;
        var target = 1f;
        var skill = 0;
        if (isLocal && TryComp<RockhillCharacterStatsComponent>(uid, out var stats))
        {
            target = stats.SneakOwnerOpacityPercent / 100f;
            skill = stats.SneakSkill;
        }
        else if (_fadingOwner == uid)
        {
            _fadingOwner = null;
        }

        if ((target < 1f || _fadingOwner == uid) && (_fadingOwner != uid || _fadeTo != target))
        {
            _fadeFrom = _fadingOwner == uid ? CurrentOpacity : 1f;
            _fadingOwner = uid;
            _fadeStarted = _timing.CurTime;
            _fadeTo = target;
            // Shorten short transitions so creeping across a penumbra feels responsive.
            _fadeSeconds = target < _fadeFrom
                ? MathF.Max(0.2f, RockhillSneakTuning.FadeInSeconds(skill) * (_fadeFrom - target) / 0.72f)
                : RockhillSneakTuning.FadeOutSeconds;
        }

        ApplyShader(uid, sprite);
    }

    internal void RefreshAfterRockhillObserverFade(EntityUid uid) => RefreshShader(uid);

    private void ApplyShader(EntityUid uid, SpriteComponent sprite)
    {
        var ownerEffect = _fadingOwner == uid;
        if (!ownerEffect && (!HasComp<InStealthComponent>(uid) ||
            _sprite.HasPostShader(sprite, ContentPostShaderIds.RockhillObserverFade) ||
            (_players.LocalEntity != uid && RockhillConcealmentComponent.IsConcealed(EntityManager, uid))))
        {
            _sprite.RemovePostShader((uid, sprite), ContentPostShaderIds.Stealth);
            return;
        }

        var shader = ownerEffect ? _silhouette : _shader;
        if (_sprite.TryGetPostShader(sprite, ContentPostShaderIds.Stealth, out var existing) &&
            existing.Shader == shader)
            return;

        _sprite.SetColor((uid, sprite), Color.White);
        _sprite.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(ContentPostShaderIds.Stealth, shader)
        {
            GetScreenTexture = !ownerEffect,
            RaiseShaderEvent = true,
            Before = ContentPostShaderIds.BeforeOutlines,
        });
    }

    private float CurrentOpacity => RockhillSneakTuning.InterpolateOpacity(
        _fadeFrom, _fadeTo, (float) (_timing.CurTime - _fadeStarted).TotalSeconds, _fadeSeconds);

    /// <summary>The current owner fade, which may still be returning to opaque after concealment ends.</summary>
    public float GetRockhillOwnerOpacity(EntityUid uid) => _fadingOwner == uid ? CurrentOpacity : 1f;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_fadingOwner is not {} uid || _fadeTo != 1f || CurrentOpacity < 1f)
            return;

        _fadingOwner = null;
        if (TryComp<SpriteComponent>(uid, out var sprite))
            ApplyShader(uid, sprite);
    }

    [SubscribeLocalEvent]
    private void OnRockhillState(Entity<RockhillCharacterStatsComponent> ent, ref AfterAutoHandleStateEvent args)
        => RefreshShader(ent.Owner);

    [SubscribeLocalEvent]
    private void OnAttach(Entity<RockhillCharacterStatsComponent> ent, ref LocalPlayerAttachedEvent args)
        => RefreshShader(ent.Owner, true);

    [SubscribeLocalEvent]
    private void OnDetach(Entity<RockhillCharacterStatsComponent> ent, ref LocalPlayerDetachedEvent args)
        => RefreshShader(ent.Owner, false);

    [SubscribeLocalEvent]
    private void OnRockhillRender(Entity<RockhillCharacterStatsComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ContentPostShaderIds.Stealth || args.Shader != _silhouette)
            return;

        args.Shader.SetParameter("opacity", GetRockhillOwnerOpacity(ent.Owner));
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<InStealthComponent> ent, ref ComponentStartup args)
    {
        SetShader((ent, ent.Comp, null), true);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<InStealthComponent> ent, ref ComponentShutdown args)
    {
        if (args.LifeStage != EntityLifeStage.Terminating)
            SetShader((ent, ent.Comp, null), false);
    }

    [SubscribeLocalEvent]
    private void OnShaderRender(Entity<InStealthComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ContentPostShaderIds.Stealth || args.Shader != _shader)
            return;

        // Distortion effect uses screen coordinates. If a player moves, the entities appear to move on screen. this
        // makes the distortion very noticeable.

        // So we need to use relative screen coordinates. The reference frame we use is the parent's position on screen.
        // this ensures that if the Stealth is not moving relative to the parent, its relative screen position remains
        // unchanged.
        var parent = Transform(ent).ParentUid;
        if (!parent.IsValid())
            return; // should never happen, but lets not kill the client.
        var parentXform = Transform(parent);
        var reference = args.Viewport.WorldToLocal(_transformSystem.GetWorldPosition(parentXform));
        reference.X = -reference.X;
        var visibility = GetVisibility(ent, ent.Comp);

        // actual visual visibility effect is limited to +/- 1.
        visibility = Math.Clamp(visibility, -1f, 1f);

        _shader.SetParameter("reference", reference);
        _shader.SetParameter("visibility", visibility);
        _shader.SetParameter("shimmer_frequency", ent.Comp.Data.ShimmerFrequency);
        _shader.SetParameter("distortion_multiplier", ent.Comp.Data.DistortionMultiplier);

        visibility = MathF.Max(0, visibility);

        var color = new Color(
            ent.Comp.Data.Tint.R * visibility,
            ent.Comp.Data.Tint.G * visibility,
            ent.Comp.Data.Tint.B * visibility,
            1);

        _sprite.SetColor((ent, args.Sprite), color);
    }
}
