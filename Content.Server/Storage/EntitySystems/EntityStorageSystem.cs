using Content.Server.Atmos.EntitySystems;
using Content.Server.Construction;
using Content.Server.Construction.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Storage.EntitySystems;

public sealed partial class EntityStorageSystem : SharedEntityStorageSystem
{
    [Dependency] private ConstructionSystem _construction = default!;
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private ContainerAirSystem _containerAir = default!;
    [Dependency] private MapSystem _mapSystem = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(EntityUid uid, EntityStorageComponent component, MapInitEvent args)
    {
        if (!component.Open && _containerAir.TryGetAir(uid, out var air) && air.TotalMoles == 0)
        {
            // If we're closed on spawn and have no air already saved, we need to pull some air into our environment from where we spawned,
            // so that we have -something-. For example, if you bought an animal crate or something.
            TakeGas(uid, component);
        }
    }

    protected override void OnComponentInit(EntityUid uid, EntityStorageComponent component, ComponentInit args)
    {
        base.OnComponentInit(uid, component, args);

        if (TryComp<ConstructionComponent>(uid, out var construction))
            _construction.AddContainer(uid, ContainerName, construction);
    }

    protected override void TakeGas(EntityUid uid, EntityStorageComponent component)
    {
        if (!_containerAir.TryGetAirtightAir(uid, out var air))
            return;

        var tile = GetOffsetTileRef(uid, component);

        if (tile != null && _atmos.GetTileMixture(tile.Value.GridUid, null, tile.Value.GridIndices, true) is { } environment)
        {
            _atmos.Merge(air, environment.RemoveVolume(air.Volume));
        }
    }

    public override void ReleaseGas(EntityUid uid, EntityStorageComponent component)
    {
        if (!_containerAir.TryGetAirtightAir(uid, out var air))
            return;

        var tile = GetOffsetTileRef(uid, component);

        if (tile != null && _atmos.GetTileMixture(tile.Value.GridUid, null, tile.Value.GridIndices, true) is { } environment)
        {
            _atmos.Merge(environment, air);
            air.Clear();
        }
    }

    private TileRef? GetOffsetTileRef(EntityUid uid, EntityStorageComponent component)
    {
        var targetCoordinates = TransformSystem.ToMapCoordinates(new EntityCoordinates(uid, component.EnteringOffset));

        if (_mapSystem.TryFindGridAt(targetCoordinates, out var gridId, out var grid))
        {
            return _mapSystem.GetTileRef(gridId, grid, targetCoordinates);
        }

        return null;
    }
}
