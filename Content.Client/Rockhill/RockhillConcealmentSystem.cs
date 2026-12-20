using System.Collections.Generic;
using Content.Client.Graphics;
using Content.Client.Stealth;
using Content.Shared.Rockhill;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Rockhill;

/// <summary>Animates deep-shadow concealment for observers; the owner uses the separate Rockhill silhouette.</summary>
public sealed partial class RockhillConcealmentSystem : EntitySystem
{
    private static readonly ProtoId<ShaderPrototype> FadeShader = "RockhillObserverFade";
    private static readonly string[] AfterShaders =
    [
        ContentPostShaderIds.Stealth, ContentPostShaderIds.FloorOcclusion, ContentPostShaderIds.Holopad,
        ContentPostShaderIds.InteractionOutline, ContentPostShaderIds.TargetOutline, ContentPostShaderIds.DragDropOutline,
    ];

    public const float RevealSeconds = 0.4f;
    public const float AttackRevealSeconds = 0.08f;

    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ClientStealthSystem _stealth = default!;

    private readonly Dictionary<EntityUid, ObserverFade> _fades = new();
    private ShaderInstance _shader = default!;

    private sealed class ObserverFade
    {
        public TimeSpan SourceUpdate;
        public TimeSpan Started;
        public float From = 1f;
        public float Target;
        public float Seconds;
    }

    public override void Initialize()
    {
        base.Initialize();
        _shader = _prototypes.Index(FadeShader).InstanceUnique();
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<RockhillConcealmentComponent> ent, ref ComponentStartup args)
        => UpdateTarget(ent, _players.LocalEntity == ent.Owner);

    [SubscribeLocalEvent]
    private void OnState(Entity<RockhillConcealmentComponent> ent, ref AfterAutoHandleStateEvent args)
        => UpdateTarget(ent, _players.LocalEntity == ent.Owner);

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<RockhillConcealmentComponent> ent, ref ComponentShutdown args)
        => Stop(ent.Owner);

    [SubscribeLocalEvent]
    private void OnAttached(Entity<RockhillConcealmentComponent> ent, ref LocalPlayerAttachedEvent args)
        => Stop(ent.Owner);

    [SubscribeLocalEvent]
    private void OnDetached(Entity<RockhillConcealmentComponent> ent, ref LocalPlayerDetachedEvent args)
        => UpdateTarget(ent, false);

    [SubscribeLocalEvent]
    private void OnRender(Entity<RockhillConcealmentComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id == ContentPostShaderIds.RockhillObserverFade && args.Shader == _shader)
            args.Shader.SetParameter("opacity", GetObserverOpacity(ent.Owner));
    }

    private void UpdateTarget(Entity<RockhillConcealmentComponent> ent, bool owner)
    {
        if (owner)
        {
            Stop(ent.Owner);
            return;
        }

        var comp = ent.Comp;
        var exists = _fades.TryGetValue(ent.Owner, out var fade);
        if (!exists && !comp.Concealed)
            return;

        var minimum = RockhillSneakTuning.ObserverConcealedOpacity(comp.Skill);
        var target = comp.Concealed ? minimum : 1f;
        if (exists && fade!.Target == target && fade.SourceUpdate == comp.ChangedAt)
            return;

        var from = exists ? Opacity(fade!) : 1f;
        var rate = comp.Concealed ? RockhillSneakTuning.ObserverHideSeconds(comp.Skill) :
            comp.AttackReveal ? AttackRevealSeconds : RevealSeconds;
        fade ??= new ObserverFade();
        fade.From = from;
        fade.Target = target;
        fade.SourceUpdate = comp.ChangedAt;
        // A newly entering observer does not replay an old fade or briefly see an already hidden target.
        fade.Started = exists || comp.ChangedAt > _timing.CurTime ? _timing.CurTime : comp.ChangedAt;
        fade.Seconds = Math.Max(0.001f, rate * MathF.Abs(target - from) / (1f - minimum));
        _fades[ent.Owner] = fade;
        Apply(ent.Owner, fade);
    }

    public override void Update(float frameTime) => UpdateFades();
    public override void FrameUpdate(float frameTime) => UpdateFades();

    private void UpdateFades()
    {
        foreach (var (uid, fade) in _fades)
        {
            if (_players.LocalEntity == uid || !HasComp<RockhillConcealmentComponent>(uid))
                Stop(uid);
            else
                Apply(uid, fade);
        }
    }

    private float Opacity(ObserverFade fade) => RockhillSneakTuning.InterpolateOpacity(
        fade.From, fade.Target, (float) (_timing.CurTime - fade.Started).TotalSeconds, fade.Seconds);

    public float GetObserverOpacity(EntityUid uid) => _fades.TryGetValue(uid, out var fade) ? Opacity(fade) : 1f;

    private void Apply(EntityUid uid, ObserverFade fade)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite) || sprite.LifeStage < ComponentLifeStage.Initialized)
            return;

        var opacity = Opacity(fade);
        if (fade.Target == 1f && opacity >= 1f)
        {
            Stop(uid);
            return;
        }

        if (!_sprites.HasPostShader(sprite, ContentPostShaderIds.RockhillObserverFade))
        {
            if (_sprites.HasPostShader(sprite, ContentPostShaderIds.Stealth))
            {
                _sprites.RemovePostShader((uid, sprite), ContentPostShaderIds.Stealth);
                _sprites.SetColor((uid, sprite), Color.White);
            }

            _sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(ContentPostShaderIds.RockhillObserverFade, _shader)
            {
                RaiseShaderEvent = true,
                After = AfterShaders,
            });
        }
    }

    private void Stop(EntityUid uid)
    {
        if (!_fades.Remove(uid) || TerminatingOrDeleted(uid) ||
            !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        _sprites.RemovePostShader((uid, sprite), ContentPostShaderIds.RockhillObserverFade);
        _stealth.RefreshAfterRockhillObserverFade(uid);
    }
}
