using System.Numerics;
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;
using static Robust.Client.Animations.AnimationTrackProperty;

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
    [Dependency] private EntityQuery<ExhaleVisualsComponent> _exhaleQuery;

    [SubscribeNetworkEvent]
    private void OnMapInit(ExhaleParticleEvent args)
    {
        var coords = GetCoordinates(args.Position);
        var spawned = SpawnAtPosition("EffectColdBreath", coords);
        var target = GetEntity(args.Target);
        var targetComp = _exhaleQuery.EnsureComp(target);

        var targetXform = Transform(target);
        var entDir = targetXform.LocalRotation.GetCardinalDir();
        var entOffset = Vector2.Zero;
        var entDrawDepth = 0;
        var animationOffset = new Vector2(0, .1f);

        foreach (var (dir, data) in targetComp.ExhaleData)
        {
            if (dir != entDir)
                continue;

            entOffset = data.Offset;
            entDrawDepth = data.DrawDepth;
            break;
        }

        var xform = Transform(spawned);
        var sprite = _spriteQuery.Comp(spawned);

        _sprite.SetDrawDepth((spawned, sprite), entDrawDepth);
        _sprite.SetOffset((spawned, sprite), entOffset);

        var curRotation = sprite.Rotation;

        switch (args.Direction)
        {
            case Direction.East:
                animationOffset.X += .1f;
                break;
            case Direction.West:
                animationOffset.X -= .1f;
                break;
        }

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
