using System.Numerics;
using Content.Shared.Body.Components;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;

namespace Content.Client.Body.Systems;

/// <summary>
/// This handles...
/// </summary>
public sealed partial class ClientExhaleVisualsSystem : EntitySystem
{
    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery;
    [Dependency] private EntityQuery<AnimationPlayerComponent> _animationQuery;

    [SubscribeNetworkEvent]
    private void OnMapInit(SendEv args)
    {
        var coords = GetCoordinates(args.Position);
        var spawned = SpawnAtPosition("EffectColdBreath", coords);

        var xform = Transform(spawned);
        var sprite = _spriteQuery.Comp(spawned);

        _sprite.SetDrawDepth((spawned, sprite), args.DrawDepth);
        _sprite.SetOffset((spawned, sprite), args.Offset);

        var animationOffset = new Vector2(0, .1f);

        switch (args.Direction)
        {
            case Direction.East:
                animationOffset.X += .05f;
                break;
            case Direction.West:
                animationOffset.X -= .05f;
                break;
        }

        var animation = new Animation
        {
            Length = TimeSpan.FromSeconds(1.5f),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Scale),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(sprite.Scale, 0f),
                        new AnimationTrackProperty.KeyFrame(sprite.Scale * 1.5f, .5f),
                        new AnimationTrackProperty.KeyFrame(new Vector2(0), 1.5f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Rotation),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(sprite.Rotation, 0f),
                        new AnimationTrackProperty.KeyFrame(sprite.Rotation + 180f, 1.5f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(TransformComponent),
                    Property = nameof(TransformComponent.LocalPosition),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(xform.LocalPosition, 0f),
                        new AnimationTrackProperty.KeyFrame(xform.LocalPosition + animationOffset, 1.5f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
            },
        };

        _animation.Play((spawned, _animationQuery.Comp(spawned)), animation, "BreathParticleAnimation");
    }
}
