using System.Numerics;
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Systems;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;
using static Robust.Client.Animations.AnimationTrackProperty;

namespace Content.Client.Body.Systems;

/// <inheritdoc/>
/// <remarks>
/// Client stores client entity creation and animation logic.
/// </remarks>
public sealed partial class ClientExhaleVisualsSystem : ExhaleVisualsSystem
{
    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery;
    [Dependency] private EntityQuery<AnimationPlayerComponent> _animationQuery;
    [Dependency] private EntityQuery<ExhaleVisualsComponent> _exhaleQuery;

    [SubscribeNetworkEvent]
    private void OnExhale(ExhaleParticleEvent args)
    {
        var target = GetEntity(args.Target);
        var targetComp = _exhaleQuery.EnsureComp(target);
        var spawned = SpawnNextToOrDrop(targetComp.SpawnId, target);

        var targetXform = Transform(target);
        var targetDir = targetXform.LocalRotation.GetCardinalDir();
        var animationOffset = Vector2.Zero;

        var sprite = _spriteQuery.Comp(spawned);
        foreach (var (dir, data) in targetComp.ExhaleData)
        {
            if (dir != targetDir)
                continue;

            animationOffset = data.AnimationDirection;
            _sprite.SetDrawDepth((spawned, sprite), data.DrawDepth);
            _sprite.SetOffset((spawned, sprite), data.Offset);
            break;
        }

        var xform = Transform(spawned);
        var curRotation = sprite.Rotation;

        var animation = new Animation
        {
            Length = TimeSpan.FromSeconds(2f),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Scale),
                    KeyFrames =
                    {
                        new KeyFrame(sprite.Scale, 0f),
                        new KeyFrame(sprite.Scale * 1.5f, .5f),
                        new KeyFrame(new Vector2(0), 2f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(TransformComponent),
                    Property = nameof(TransformComponent.LocalPosition),
                    KeyFrames =
                    {
                        new KeyFrame(xform.LocalPosition, 0f),
                        new KeyFrame(xform.LocalPosition + animationOffset, 2f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Rotation),
                    KeyFrames =
                    {
                        new KeyFrame(curRotation, 0f),
                        new KeyFrame(curRotation + new Angle(45), 2f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Linear,
                },
            },
        };

        _animation.Play((spawned, _animationQuery.Comp(spawned)), animation, "BreathParticleAnimation");
    }
}
