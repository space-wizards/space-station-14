using Robust.Shared.Network;

namespace Content.Shared.EntityEffects.Effects.EntitySpawning;

/// <summary>
/// Spawns a number of entities of a given prototype at the coordinates of this entity.
/// Amount is modified by scale.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class SpawnEntityEntityEffectSystem : EntityEffectSystem<TransformComponent, SpawnEntity>
{
    [Dependency] private INetManager _net = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnEntity> args)
    {
        var quantity = args.Effect.Number * (int)Math.Floor(args.Scale);
        var proto = args.Effect.Entity;

        if (args.Effect.Predicted)
        {
            var span = args.Effect.SpawnedKeyOut != null ? args.Context.AllocateCollection(args.Effect.SpawnedKeyOut.Value) : null;

            for (var i = 0; i < quantity; i++)
            {
                var spawned = PredictedSpawnNextToOrDrop(proto, entity, entity.Comp);
                if (args.Effect.SpawnedKeyOut != null)
                    span[i] = spawned;
            }
        }
        else if (_net.IsServer)
        {
            var span = args.Effect.SpawnedKeyOut != null ? args.Context.AllocateCollection(args.Effect.SpawnedKeyOut.Value) : null;

            for (var i = 0; i < quantity; i++)
            {
                var spawned = SpawnNextToOrDrop(proto, entity, entity.Comp);
                if (args.Effect.SpawnedKeyOut != null)
                    span[i] = spawned;
            }
        }
    }
}

/// <inheritdoc cref="BaseSpawnEntityEntityEffect{T}"/>
public sealed partial class SpawnEntity : BaseSpawnEntityEntityEffect<SpawnEntity>;
