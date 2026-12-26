using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.IconSmoothing.Smoothings;

/// <summary>
/// Joins entities that have a front and a back into a line that can turn corners, such as a sofa.
/// Requires <see cref="IconSmoothComponent.Directional"/>.
/// </summary>
/// <remarks>
/// Works like Minecraft stairs: a piece becomes a corner when the piece in front of or behind it is perpendicular to it.
/// Unlike stairs we also have armrests at the ends, so a corner additionally needs a straight piece next to it.
/// The states, using the directions of a sprite that faces south:
/// <code>
/// 0 - alone           4 - corner, west + south (front)
/// 1 - east            5 - corner, east + south (front)
/// 2 - west            6 - corner, east + north (back)
/// 3 - east + west     7 - corner, west + north (back)
/// </code>
/// </remarks>
public sealed partial class SnakeSpriteSmoothing : ISpriteSmoothState
{
    private static readonly Direction[] Sides = [Direction.East, Direction.West];

    [DataField(required: true)]
    public string Base { get; set; }

    [DataField(required: true)]
    public HashSet<string> Mask { get; set; }

    [DataField]
    public string LayerKey { get; set; } = "snake";

    [DataField]
    public int? Index { get; set; }

    [DataField]
    public ProtoId<ShaderPrototype>? Shader { get; set; }

    public void InitializeStates(Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        sprite.LayerMapSet(entity.AsNullable(), LayerKey, sprite.AddRsiLayer(entity.AsNullable(), Base + 0, index: Index));
    }

    public IEnumerable<SpriteLayer> EnumerateStates(HashSet<string>?[] layers, Direction facing, Entity<SpriteComponent> entity, SpriteSystem sprite)
    {
        var neighbors = new Direction?[layers.Length];
        for (var i = 0; i < layers.Length; i++)
        {
            neighbors[i] = GetRelativeFacing(layers[i], facing);
        }

        yield return new SpriteLayer(LayerKey, Base + GetState(neighbors));
    }

    private Direction? GetRelativeFacing(HashSet<string>? keys, Direction facing)
    {
        if (keys == null)
            return null;

        foreach (var key in Mask)
        {
            for (var i = 0; i < IconSmoothSystem.Directions; i += 2)
            {
                if (keys.Contains(IconSmoothSystem.GetDirectionalKey(key, (Direction)i)))
                    return Rotate((Direction)i, -(int)facing);
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the state of a piece.
    /// </summary>
    /// <param name="neighbors">
    /// Where the pieces around us are facing, indexed by <see cref="Direction"/>. Null if there is none.
    /// Everything is relative to us, as if we were facing south.
    /// </param>
    public static int GetState(Direction?[] neighbors)
    {
        foreach (var side in Sides)
        {
            if (!CanBeCorner(neighbors[(int)side], neighbors[(int)side.GetOpposite()]))
                continue;

            // The backrest has to go around the corner without swapping sides.
            if (neighbors[(int)Direction.South] == side)
                return side == Direction.West ? 4 : 5;

            if (neighbors[(int)Direction.North] == side.GetOpposite())
                return side == Direction.East ? 6 : 7;
        }

        var state = 0;
        if (IsSideJoined(neighbors, Direction.East))
            state |= 1;
        if (IsSideJoined(neighbors, Direction.West))
            state |= 2;

        return state;
    }

    private static bool IsSideJoined(Direction?[] neighbors, Direction side)
    {
        switch (neighbors[(int)side])
        {
            case Direction.South:
                return true;
            case Direction.East or Direction.West:
                // We are in front of or behind this piece. See if that makes it a corner, by looking at the pieces on its sides.
                var facing = neighbors[(int)side]!.Value;
                var toFront = Rotate(side, side == Direction.East ? -1 : 1);
                var toBack = Rotate(side, side == Direction.East ? 1 : -1);
                var (used, free) = facing == side ? (toBack, toFront) : (toFront, toBack);

                return CanBeCorner(RelativeTo(neighbors[(int)used], facing), RelativeTo(neighbors[(int)free], facing));
            default:
                return false;
        }
    }

    /// <summary>
    /// A corner continues a straight line on one side, and has nothing to be joined with on the other.
    /// </summary>
    private static bool CanBeCorner(Direction? used, Direction? free)
    {
        return used == Direction.South && free is null or Direction.North;
    }

    private static Direction? RelativeTo(Direction? direction, Direction facing)
    {
        return direction is { } value ? Rotate(value, -(int)facing) : null;
    }

    private static Direction Rotate(Direction direction, int steps)
    {
        return (Direction)(((int)direction + steps + 8) % 8);
    }
}
