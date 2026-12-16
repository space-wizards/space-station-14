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

    [SubscribeLocalEvent]
    private void OnMapInit(SendEv args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var xform = Transform(ent);
        var sprite = _spriteQuery.Comp(ent);

        _sprite.SetDrawDepth((ent, sprite), ent.Comp.DrawDepth);
        _sprite.SetOffset((ent, sprite), ent.Comp.Offset);

        var animation = new Animation
        {
            Length = TimeSpan.FromSeconds(1),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Scale),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(sprite.Scale, 0f),
                        new AnimationTrackProperty.KeyFrame(new Vector2(0f), 1f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(TransformComponent),
                    Property = nameof(TransformComponent.LocalRotation),
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(xform.LocalRotation, 0f),
                        new AnimationTrackProperty.KeyFrame(xform.LocalRotation + 90f, 1f),
                    },
                    InterpolationMode = AnimationInterpolationMode.Cubic,
                },
            },
        };

        _animation.Play((ent.Owner, _animationQuery.Comp(ent)), animation, "BreathParticleAnimation");
    }
}
