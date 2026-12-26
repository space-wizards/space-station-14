using System.Numerics;
using Content.Client.StatusIcon;
using Content.Client.UserInterface.Systems;
using Content.Shared.Body.Systems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using static Robust.Shared.Maths.Color;

namespace Content.Client.Overlays;

/// <summary>
/// Overlay that shows a health bar on mobs.
/// </summary>
public sealed class EntityHealthBarOverlay : Overlay
{
    /// <summary>
    /// Time between damageable cache updates.
    /// Check raises event so it should not be spammed for each frame.
    /// </summary>
    private static readonly TimeSpan DamageableCacheUpdatePeriod = TimeSpan.FromSeconds(0.8);

    private readonly IEntityManager _entManager;
    private readonly IPrototypeManager _prototype;
    private readonly IGameTiming _timing;

    private readonly SharedTransformSystem _transform;
    private readonly MobStateSystem _mobStateSystem;
    private readonly StatusIconSystem _statusIconSystem;
    private readonly SpriteSystem _spriteSystem;
    private readonly ProgressColorSystem _progressColor;
    private readonly HealthSeveritySystem _severity;
    private readonly DamageableSystem _damageable;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;
    public HashSet<ProtoId<DamageContainerPrototype>> DamageContainers = new();
    public ProtoId<StatusIconPrototype>? StatusIcon;

    /// <summary>
    /// List of entities which were confirmed being able to take damage.
    /// Is used as additional check for filtering entities to which display
    /// should be attached.
    /// </summary>
    private readonly HashSet<EntityUid> _damageableCache = new();
    private TimeSpan _nextUpdateDamageableCache = TimeSpan.Zero;

    public EntityHealthBarOverlay(IEntityManager entManager, IPrototypeManager prototype, IGameTiming timing)
    {
        _entManager = entManager;
        _prototype = prototype;
        _timing = timing;
        _transform = _entManager.System<SharedTransformSystem>();
        _mobStateSystem = _entManager.System<MobStateSystem>();
        _statusIconSystem = _entManager.System<StatusIconSystem>();
        _spriteSystem = _entManager.System<SpriteSystem>();
        _progressColor = _entManager.System<ProgressColorSystem>();
        _severity = _entManager.System<HealthSeveritySystem>();
        _damageable = _entManager.System<DamageableSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var rotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var xformQuery = _entManager.GetEntityQuery<TransformComponent>();
        var spriteQuery = _entManager.GetEntityQuery<SpriteComponent>();

        const float scale = 1f;
        var scaleMatrix = Matrix3Helpers.CreateScale(new Vector2(scale, scale));
        var rotationMatrix = Matrix3Helpers.CreateRotation(-rotation);
        _prototype.Resolve(StatusIcon, out var statusIcon);

        var isDamageableCacheUpdateRequired = false;
        if (_timing.CurTime > _nextUpdateDamageableCache)
        {
            isDamageableCacheUpdateRequired = true;
            _nextUpdateDamageableCache = _timing.CurTime + DamageableCacheUpdatePeriod;
            _damageableCache.Clear();
        }

        var query = _entManager.AllEntityQueryEnumerator<MobThresholdsComponent, MobStateComponent, DamageableComponent>();
        while (query.MoveNext(out var uid,
            out var mobThresholdsComponent,
            out var mobStateComponent,
            out var damageableComponent))
        {
            if (statusIcon != null && !_statusIconSystem.IsVisible((uid, _entManager.GetComponent<MetaDataComponent>(uid)), statusIcon))
                continue;

            // We want the stealth user to still be able to see his health bar himself
            if (!xformQuery.TryGetComponent(uid, out var xform) ||
                xform.MapID != args.MapId)
                continue;

            var canDamage = isDamageableCacheUpdateRequired
                ? _damageable.CanBeDamagedBy((uid, damageableComponent), DamageContainers)
                : _damageableCache.Contains(uid);

            if (!canDamage)
                continue;

            if (isDamageableCacheUpdateRequired)
                _damageableCache.Add(uid);

            if (!spriteQuery.TryGetComponent(uid, out var sprite))
                continue;

            // we use the status icon component bounds if specified otherwise use sprite
            var bounds = _entManager.GetComponentOrNull<StatusIconComponent>(uid)?.Bounds ?? _spriteSystem.GetLocalBounds(
                (uid, sprite));
            var worldPos = _transform.GetWorldPosition(xform, xformQuery);

            if (!bounds.Translated(worldPos).Intersects(args.WorldAABB))
                continue;

            // we are all progressing towards death every day
            var testState = mobStateComponent.CurrentState > MobState.Alive ? MobState.Critical : MobState.Alive;
            float severity = 1f - _severity.GetDamagePercent(
                    (uid, mobStateComponent, mobThresholdsComponent, damageableComponent), testState);

            var worldPosition = _transform.GetWorldPosition(xform);
            var worldMatrix = Matrix3Helpers.CreateTranslation(worldPosition);

            var scaledWorld = Matrix3x2.Multiply(scaleMatrix, worldMatrix);
            var matty = Matrix3x2.Multiply(rotationMatrix, scaledWorld);

            handle.SetTransform(matty);

            var yOffset = bounds.Height * EyeManager.PixelsPerMeter / 2 - 3f;
            var widthOfMob = bounds.Width * EyeManager.PixelsPerMeter;

            var position = new Vector2(sprite.Offset.X - widthOfMob / EyeManager.PixelsPerMeter / 2, sprite.Offset.Y + yOffset / EyeManager.PixelsPerMeter);
            var color = GetProgressColor(severity, _mobStateSystem.IsCritical(uid, mobStateComponent));

            // Hardcoded width of the progress bar because it doesn't match the texture.
            const float startX = 8f;
            var endX = widthOfMob - 8f;

            var xProgress = (endX - startX) * severity + startX;

            var boxBackground = new Box2(new Vector2(startX, 0f) / EyeManager.PixelsPerMeter, new Vector2(endX, 3f) / EyeManager.PixelsPerMeter);
            boxBackground = boxBackground.Translated(position);
            handle.DrawRect(boxBackground, Black.WithAlpha(192));

            var boxMain = new Box2(new Vector2(startX, 0f) / EyeManager.PixelsPerMeter, new Vector2(xProgress, 3f) / EyeManager.PixelsPerMeter);
            boxMain = boxMain.Translated(position);
            handle.DrawRect(boxMain, color);

            var pixelDarken = new Box2(new Vector2(startX, 2f) / EyeManager.PixelsPerMeter, new Vector2(xProgress, 3f) / EyeManager.PixelsPerMeter);
            pixelDarken = pixelDarken.Translated(position);
            handle.DrawRect(pixelDarken, Black.WithAlpha(128));
        }
    }

    public Color GetProgressColor(float progress, bool crit)
    {
        if (crit)
            progress = 0;

        return _progressColor.GetProgressColor(progress);
    }
}
