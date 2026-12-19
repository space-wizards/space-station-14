using System.Linq;
using Content.Shared.Decals;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Decals;

public sealed partial class DecalSystem
{
    [Dependency] private IRobustRandom _random = default!;

    private string[] _burntDecals = [];

    /// <summary>
    /// Maximum number of burnt decals allowed on a single tile.
    /// </summary>
    public const int MaxBurntDecalsPerTile = 4;

    [SubscribeLocalEvent]
    private void OnDecalPrototypesReloaded(PrototypesReloadedEventArgs ev)
    {
        if (ev.WasModified<DecalPrototype>())
            CacheBurntDecals();
    }

    private void CacheBurntDecals()
    {
        _burntDecals = [.. ProtoMan.EnumeratePrototypes<DecalPrototype>().Where(p => p.Tags.Contains("burnt")).Select(p => p.ID)];
    }

    /// <summary>
    /// Places <paramref name="count"/> random burnt decals on a grid tile
    /// without exceeding <paramref name="maxDecals"/> burnt decals on it.
    /// </summary>
    /// <returns>The number of decals placed.</returns>
    public int AddBurntDecals(EntityUid gridId, Vector2i tilePos, int count = 1, int maxDecals = MaxBurntDecalsPerTile)
    {
        if (_burntDecals.Length == 0 || count <= 0)
            return 0;

        var decals = GetDecalsInRange(gridId, tilePos);
        var burntCount = 0;
        foreach (var (_, decal) in decals)
        {
            // Count decals only on this tile.
            if (decal.Coordinates.Floored() != tilePos)
                continue;

            if (Array.IndexOf(_burntDecals, decal.Id) != -1)
                burntCount++;
        }

        var toPlace = Math.Min(count, maxDecals - burntCount);
        var coords = new EntityCoordinates(gridId, tilePos);
        var placed = 0;

        for (var i = 0; i < toPlace; i++)
        {
            if (TryAddDecal(_burntDecals[_random.Next(_burntDecals.Length)], coords, out _, cleanable: true))
                placed++;
            else
                break;
        }

        return placed;
    }
}
