using System.Numerics;
using Content.Shared.Salvage.Fulton;
using JetBrains.Annotations;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Utility;
using Robust.Shared.Spawners;

namespace Content.Client.Salvage;

public sealed partial class ClientFultonSystem : FultonSystem
{
    [Dependency] private AnimationPlayerSystem _player = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private AppearanceSystem _appearance = default!;

    private static readonly TimeSpan AnimationDuration = TimeSpan.FromSeconds(0.4);

    private static readonly Animation InitialAnimation = new()
    {
        Length = AnimationDuration,
        AnimationTracks =
        {
            new AnimationTrackSpriteFlick
            {
                LayerKey = FultonVisualLayers.Base,
                KeyFrames =
                {
                    new AnimationTrackSpriteFlick.KeyFrame(new RSI.StateId("fulton_expand"), 0f),
                    new AnimationTrackSpriteFlick.KeyFrame(new RSI.StateId("fulton_balloon"), 0.4f),
                }
            }
        }
    };

    private static readonly Animation FultonAnimation = new()
    {
        Length = TimeSpan.FromSeconds(0.8f),
        AnimationTracks =
        {
            new AnimationTrackComponentProperty()
            {
                ComponentType = typeof(SpriteComponent),
                Property = nameof(SpriteComponent.Offset),
                KeyFrames =
                {
                    new AnimationTrackProperty.KeyFrame(Vector2.Zero, 0f),
                    new AnimationTrackProperty.KeyFrame(new Vector2(0f, -0.3f), 0.3f),
                    new AnimationTrackProperty.KeyFrame(new Vector2(0f, 20f), 0.5f),
                }
            }
        }
    };

    [SubscribeNetworkEvent]
    private void OnFultonMessage(FultonAnimationMessage ev)
    {
        var entity = GetEntity(ev.Entity);
        var coordinates = GetCoordinates(ev.Coordinates);

        if (Deleted(entity))
            return;

        var animationEnt = SpawnAtPosition(null, coordinates);
        // TODO: Spawn fulton layer
        var sprite = AddComp<SpriteComponent>(animationEnt);

        _sprite.CopySprite(entity, animationEnt);
        _appearance.CopyData(entity, animationEnt);

        sprite.NoRotation = true;
        var effectLayer = _sprite.AddLayer((animationEnt, sprite), new SpriteSpecifier.Rsi(new ResPath("Objects/Tools/fulton_balloon.rsi"), "fulton_balloon"));
        _sprite.LayerSetOffset((animationEnt, sprite), effectLayer, EffectOffset + new Vector2(0f, 0.5f));

        var despawn = AddComp<TimedDespawnComponent>(animationEnt);
        despawn.Lifetime = 1.5f;

        _player.Play(animationEnt, FultonAnimation, "fulton-animation");
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<FultonedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateAppearance(ent.Owner, ent.Comp);
    }

    protected override void UpdateAppearance(EntityUid uid, FultonedComponent component)
    {
        if (!component.Effect.IsValid())
            return;

        var startTime = component.NextFulton - component.FultonDuration;
        var elapsed = Timing.CurTime - startTime;

        if (elapsed >= AnimationDuration)
        {
            return;
        }

        _player.Play(component.Effect, InitialAnimation, "fulton");
    }

    [UsedImplicitly]
    public enum FultonVisualLayers : byte
    {
        Base,
    }
}
