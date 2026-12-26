using Content.Shared.Atmos.Components;
using Content.Shared.Audio;
using Content.Shared.CCVar;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using System.Numerics;
using Content.Shared.Damage.Components;
using Content.Shared.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

// shuttle impact damage ported from Goobstation (AGPLv3) with agreement of all coders involved
public sealed partial class ShuttleSystem
{
    [Dependency] private EntityQuery<DamageableComponent> _damageableQuery = default!;
    [Dependency] private EntityQuery<MovedByPressureComponent> _movedByPressureQuery = default!;
    [Dependency] private EntityQuery<ShuttleComponent> _shuttleQuery = default!;
    [Dependency] private EntityQuery<BroadphaseComponent> _broadphaseQuery = default!;

    private bool _enabled;
    private float _minimumImpactInertia;
    private float _minimumImpactVelocity;
    private float _tileBreakEnergyMultiplier;
    private float _damageMultiplier;
    private float _structuralDamage;
    private float _sparkEnergy;
    private float _impactRadius;
    private float _impactSlowdown;
    private float _minThrowVelocity;
    private float _massBias;
    private float _inertiaScaling;
    // refreshed on prototype reload
    private float _platingMass;

    private const float _sparkChance = 0.2f;
    // shuttle mass to consider the neutral point for inertia scaling: 100 tiles at standard weight
    private const float _baseShuttleMass = 100f * TileDensityMultiplier;
    // exists primarily for optimisation so not a cvar
    private const float _minImpulseVelocity = 0.07f;
    // high-speed collisions tend to be a series of increasingly smaller collisions so don't spam admin logs
    private readonly TimeSpan _adminLogSpacing = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ImpactKnockdownTime = TimeSpan.FromSeconds(5);

    private const LookupFlags ImpactLookupFlags = LookupFlags.All & ~LookupFlags.Contained;

    private readonly SoundCollectionSpecifier _shuttleImpactSound = new("ShuttleImpactSound");
    private readonly ProtoId<ContentTileDefinition> _platingId = "Plating";
    private readonly EntProtoId _sparkEffect = "EffectSparks";

    // for _adminLogSpacing
    private readonly Dictionary<EntityUid, TimeSpan> _impactedAt = new();
    private TimeSpan _nextImpactedAtPrune;

    private readonly HashSet<Entity<TransformComponent>> _impactEnts = new();
    private readonly HashSet<Vector2i> _regionTiles = new();
    private readonly List<ImpactTileData> _impactTiles = new();
    private readonly Dictionary<Vector2i, int> _impactTileIndex = new();
    private readonly List<(Vector2i, Tile)> _brokenTiles = new();
    private readonly List<Vector2i> _sparkTiles = new();
    private readonly List<Entity<PhysicsComponent>> _gridThrowList = new();
    private readonly HashSet<EntityUid> _gridThrowProcessed = new();

    private readonly DamageSpecifier _impactDamage = new()
    {
        DamageDict =
        {
            ["Blunt"] = 0,
            ["Structural"] = 0
        }
    };

    // Per-tick buffered events just so 1 contact doesn't double the impact.
    private readonly Dictionary<EntityUid, Vector2> _pendingGridThrows = new();
    private readonly HashSet<EntityUid> _thrownByImpact = new();
    private readonly HashSet<(EntityUid, EntityUid)> _impactSoundPairs = new();

    private void InitializeImpact()
    {
        SubscribeLocalEvent<ShuttleComponent, StartCollideEvent>(OnShuttleCollide);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnImpactPrototypesReloaded);

        Subs.CVar(_cfg, CCVars.ImpactEnabled, value => _enabled = value, true);
        Subs.CVar(_cfg, CCVars.MinimumImpactInertia, value => _minimumImpactInertia = value, true);
        Subs.CVar(_cfg, CCVars.MinimumImpactVelocity, value => _minimumImpactVelocity = value, true);
        Subs.CVar(_cfg, CCVars.TileBreakEnergyMultiplier, value => _tileBreakEnergyMultiplier = value, true);
        Subs.CVar(_cfg, CCVars.ImpactDamageMultiplier, value => _damageMultiplier = value, true);
        Subs.CVar(_cfg, CCVars.ImpactStructuralDamage, value => _structuralDamage = value, true);
        Subs.CVar(_cfg, CCVars.SparkEnergy, value => _sparkEnergy = value, true);
        Subs.CVar(_cfg, CCVars.ImpactRadius, value => _impactRadius = value, true);
        Subs.CVar(_cfg, CCVars.ImpactSlowdown, value => _impactSlowdown = value, true);
        Subs.CVar(_cfg, CCVars.ImpactMinThrowVelocity, value => _minThrowVelocity = value, true);
        Subs.CVar(_cfg, CCVars.ImpactMassBias, value => _massBias = value, true);
        Subs.CVar(_cfg, CCVars.ImpactInertiaScaling, value => _inertiaScaling = value, true);

        _platingMass = ProtoMan.Index(_platingId).Mass;
    }

    private void OnImpactPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<ContentTileDefinition>())
            _platingMass = ProtoMan.Index(_platingId).Mass;
    }

    /// <summary>
    /// Throws entities on grids hit this tick, once per grid, and clears the per-tick impact state.
    /// </summary>
    private void UpdateImpacts()
    {
        foreach (var (gridUid, direction) in _pendingGridThrows)
        {
            if (direction.Length() <= _minImpulseVelocity || TerminatingOrDeleted(gridUid))
                continue;

            ThrowEntitiesOnGrid(gridUid, direction);
        }

        _pendingGridThrows.Clear();
        _thrownByImpact.Clear();
        _impactSoundPairs.Clear();

        var curTime = _gameTiming.CurTime;

        if (_impactedAt.Count == 0 || curTime < _nextImpactedAtPrune)
            return;

        _nextImpactedAtPrune = curTime + _adminLogSpacing;

        foreach (var (uid, time) in _impactedAt)
        {
            if (curTime >= time + _adminLogSpacing)
                _impactedAt.Remove(uid);
        }
    }

    /// <summary>
    /// Handles collision between two shuttles, applying impact damage and effects.
    /// </summary>
    private void OnShuttleCollide(EntityUid uid, ShuttleComponent component, ref StartCollideEvent args)
    {
        // The event is raised on both grids and this handles both of them, so only handle it once.
        _shuttleQuery.TryComp(args.OtherEntity, out var comp);

        if (comp != null && uid.Id > args.OtherEntity.Id)
            return;

        if (TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid)
            || TerminatingOrDeleted(args.OtherEntity) || EntityManager.IsQueuedForDeletion(args.OtherEntity)
        )
            return;

        if (!_gridQuery.TryComp(args.OurEntity, out var ourGrid) ||
            !_gridQuery.TryComp(args.OtherEntity, out var otherGrid)
        )
            return;

        var ourBody = args.OurBody;
        var otherBody = args.OtherBody;

        // TODO: Would also be nice to have a continuous sound for scraping.
        var ourXform = Transform(args.OurEntity);
        var otherXform = Transform(args.OtherEntity);
        var worldPoints = args.WorldPoints;
        var worldNormal = args.WorldNormal;

        var selfImmune = component.Invulnerable;
        var otherImmune = component.Harmless;
        var otherShove = 1f;
        if (comp != null)
        {
            selfImmune |= comp.Harmless;
            otherImmune |= comp.Invulnerable;
            otherShove = comp.CollisionShoveFactor;
        }

        for (var i = 0; i < worldPoints.Length; i++)
        {
            var worldPoint = worldPoints[i];

            var ourPoint = _transform.ToCoordinates((args.OurEntity, ourXform), new MapCoordinates(worldPoint, ourXform.MapID));
            var otherPoint = _transform.ToCoordinates((args.OtherEntity, otherXform), new MapCoordinates(worldPoint, otherXform.MapID));

            var ourVelocity = _physics.GetLinearVelocity(args.OurEntity, ourPoint.Position, ourBody, ourXform);
            var otherVelocity = _physics.GetLinearVelocity(args.OtherEntity, otherPoint.Position, otherBody, otherXform);
            var topDiff = (ourVelocity - otherVelocity);
            var jungleDiff = topDiff.Length();

            // Get the velocity in relation to the contact normal
            // If this still causes issues see https://box2d.org/posts/2020/06/ghost-collisions/
            // This should only be a potential problem on chunk seams.
            var dotProduct = MathF.Abs(Vector2.Dot(topDiff.Normalized(), worldNormal.Normalized()));
            jungleDiff *= dotProduct;

            // this is cursed but makes it so that collisions of small grid with large grid count the inertia as being approximately the small grid's
            var effectiveInertiaMult = (ourBody.FixturesMass * otherBody.FixturesMass) / (ourBody.FixturesMass + otherBody.FixturesMass);
            var effectiveInertia = jungleDiff * effectiveInertiaMult;

            // TODO: squish damage so that a tiny splinter grid can't stop 2 big grids by being in the way
            if (jungleDiff < _minimumImpactVelocity && effectiveInertia < _minimumImpactInertia
                || ourXform.MapUid == null
                || float.IsNaN(jungleDiff))
            {
                continue;
            }

            // Play impact sound, once per grid pair per tick as one crash starts many contacts.
            if (_impactSoundPairs.Add((uid, args.OtherEntity)))
            {
                var coordinates = new EntityCoordinates(ourXform.MapUid.Value, worldPoint);
                var volume = MathF.Min(10f, MathF.Pow(jungleDiff, 0.5f) - 5f);
                var audioParams = AudioParams.Default.WithVariation(SharedContentAudioSystem.DefaultVariation).AddVolume(volume);
                _audio.PlayPvs(_shuttleImpactSound, coordinates, audioParams);
            }

            // if we're not enabled, stop after playing sound
            if (!_enabled)
                continue;

            // Convert the collision point directly to tile indices
            var ourTile = new Vector2i((int)Math.Floor(ourPoint.X / ourGrid.TileSize), (int)Math.Floor(ourPoint.Y / ourGrid.TileSize));
            var otherTile = new Vector2i((int)Math.Floor(otherPoint.X / otherGrid.TileSize), (int)Math.Floor(otherPoint.Y / otherGrid.TileSize));

            var ourMass = GetRegionMass(args.OurEntity, ourGrid, ourTile, _impactRadius, out var ourTiles);
            var otherMass = GetRegionMass(args.OtherEntity, otherGrid, otherTile, _impactRadius, out var otherTiles);

            // just in case
            if (ourTiles == 0 || otherTiles == 0)
                continue;

            Log.Debug($"Shuttle impact of {ToPrettyString(args.OurEntity)} with {ToPrettyString(args.OtherEntity)}; our mass: {ourMass}, other: {otherMass}, velocity {jungleDiff}, impact point {worldPoint}");

            // E = MV^2/2
            var energyMult = MathF.Pow(jungleDiff, 2) / 2;
            // mass-based damage reduction to grid with more mass so that plastitanium block rammer doesn't die to lattice
            var ourMassDR = MathF.Max(otherMass / ourMass, 1f);
            var otherMassDR = MathF.Max(ourMass / otherMass, 1f);
            // multiplier to make large grids not just bonk against each other
            var inertiaMult = MathF.Pow(effectiveInertiaMult / _baseShuttleMass, _inertiaScaling);
            var toUsEnergy = otherMass * energyMult * inertiaMult * ourMassDR;
            var toOtherEnergy = ourMass * energyMult * inertiaMult * otherMassDR;

            var impact = LogImpact.High;
            // if impact isn't tiny, log it as extreme
            if (toUsEnergy + toOtherEnergy > 2f * _tileBreakEnergyMultiplier * _platingMass)
                impact = LogImpact.Extreme;
            // TODO: would be nice for it to also log who is piloting the grid(s)
            if (CheckShouldLog(args.OurEntity) && CheckShouldLog(args.OtherEntity))
                _logger.Add(LogType.ShuttleImpact, impact, $"Shuttle impact of {ToPrettyString(args.OurEntity)} with {ToPrettyString(args.OtherEntity)} at {worldPoint}");

            _impactedAt[args.OurEntity] = _gameTiming.CurTime;
            _impactedAt[args.OtherEntity] = _gameTiming.CurTime;

            // uses local region mass for slowdown calculation so lattice doesn't have same slowdown as wall block
            var totalInertia = ourVelocity * ourMass + otherVelocity * otherMass;
            var inelasticVel = totalInertia / (ourMass + otherMass);

            DoGridImpact((args.OurEntity, ourGrid, ourXform, ourBody), args.OurFixture, inelasticVel, ourVelocity, ourTile, ourTiles, toUsEnergy, !selfImmune, component.CollisionShoveFactor);
            DoGridImpact((args.OtherEntity, otherGrid, otherXform, otherBody), args.OtherFixture, inelasticVel, otherVelocity, otherTile, otherTiles, toOtherEnergy, !otherImmune, otherShove);
        }
    }

    private void DoGridImpact(Entity<MapGridComponent, TransformComponent, PhysicsComponent> ent,
                              Fixture fix,
                              Vector2 inelasticVelocity,
                              Vector2 velocity,
                              Vector2i tile,
                              int tiles,
                              float energy,
                              bool destructive,
                              float shoveFactor)
    {
        // for readability to not have .Comp1 .Comp2 for everything
        var (_, grid, _, body) = ent;

        // radius in which to actually do things so we don't hurt person 4 tiles away on slow bump
        var radius = Math.Min(_impactRadius, MathF.Sqrt(energy / _tileBreakEnergyMultiplier / _platingMass));

        // slow us down since destroying impacting grid tiles prevents the collision
        // without this impacts which destroy tiles just make grids slice straight through each other
        var postImpactVelocity = Vector2.Lerp(velocity, inelasticVelocity, MathF.Min(1f, _impactSlowdown * tiles * fix.Density / body.FixturesMass));
        var deltaV = -velocity + postImpactVelocity;
        _physics.ApplyLinearImpulse(ent, deltaV * body.FixturesMass, body: body);

        // process tile and entity damage
        if (destructive)
            ProcessImpactZone(ent, grid, tile, energy, deltaV.Normalized(), radius);

        // throw every entity on the grid later in the tick, once, with every impact's velocity change
        deltaV *= shoveFactor;
        _pendingGridThrows.TryGetValue(ent, out var pending);
        _pendingGridThrows[ent] = pending - deltaV;
    }

    /// <summary>
    /// Knocks and throws all unbuckled entities on the specified grid.
    /// </summary>
    private void ThrowEntitiesOnGrid(EntityUid gridUid, Vector2 direction)
    {
        var minsq = _minThrowVelocity * _minThrowVelocity;

        // iterate all dynamic entities on the grid
        if (!_broadphaseQuery.TryComp(gridUid, out var lookup) || !_gridQuery.TryComp(gridUid, out var gridComp))
            return;

        var gridBox = gridComp.LocalAABB;
        _gridThrowList.Clear();
        _gridThrowProcessed.Clear();
        var state = (_gridThrowList, _gridThrowProcessed, _physicsQuery);
        lookup.DynamicTree.QueryAabb(ref state, GridQueryCallback, gridBox, true);
        lookup.SundriesTree.QueryAabb(ref state, GridQueryCallback, gridBox, true);

        var speedSquared = direction.LengthSquared();
        var throwing = speedSquared > minsq;
        var speed = MathF.Sqrt(speedSquared);

        foreach (var ent in _gridThrowList)
        {
            // already thrown by the impact itself
            if (_thrownByImpact.Contains(ent))
                continue;

            // don't throw if buckled
            if (_buckle.IsBuckled(ent, _buckleQuery.CompOrNull(ent)))
                continue;

            // don't throw them if they have magboots
            if (_movedByPressureQuery.TryComp(ent, out var moved) && !moved.Enabled)
                continue;

            if (throwing)
            {
                _stuns.TryCrawling(ent.Owner, ImpactKnockdownTime);
                _throwing.TryThrow(ent, direction, ent.Comp, Transform(ent), speed, playSound: false);
            }
            else
            {
                _physics.ApplyLinearImpulse(ent, direction * ent.Comp.Mass, body: ent.Comp);
            }
        }

        _gridThrowList.Clear();
    }

    private static bool GridQueryCallback(
        ref (List<Entity<PhysicsComponent>> List, HashSet<EntityUid> Processed, EntityQuery<PhysicsComponent> PhysicsQuery) state,
        in EntityUid uid)
    {
        if (state.Processed.Add(uid) && state.PhysicsQuery.TryComp(uid, out var body))
            state.List.Add((uid, body));

        return true;
    }

    private static bool GridQueryCallback(
        ref (List<Entity<PhysicsComponent>> List, HashSet<EntityUid> Processed, EntityQuery<PhysicsComponent> PhysicsQuery) state,
        in FixtureProxy proxy)
    {
        var owner = proxy.Entity;
        return GridQueryCallback(ref state, in owner);
    }

    /// <summary>
    /// A tile in an impact zone.
    /// </summary>
    private record struct ImpactTileData(Vector2i Tile, float Energy, float DistanceFactor, float Mass, bool CanBreak);

    /// <summary>
    /// Gets the tile on <paramref name="gridUid"/> an entity directly parented to it is on,
    /// or null if it's parented to something else.
    /// </summary>
    private static Vector2i? GetLocalTile(EntityUid gridUid, MapGridComponent grid, TransformComponent xform)
    {
        if (xform.ParentUid != gridUid)
            return null;

        var pos = xform.LocalPosition;
        return new Vector2i((int) MathF.Floor(pos.X / grid.TileSize), (int) MathF.Floor(pos.Y / grid.TileSize));
    }

    /// <summary>
    /// Gets the local bounds covering tiles from <paramref name="min"/> to <paramref name="max"/> inclusive.
    /// </summary>
    private static Box2 GetTileRangeBounds(MapGridComponent grid, Vector2i min, Vector2i max)
    {
        return new Box2(min * grid.TileSize, (max + Vector2i.One) * grid.TileSize)
            .Enlarged(EntityLookupSystem.TileEnlargementRadius);
    }

    /// <summary>
    /// Gets the total mass of all entities and tiles belonging to this grid in a circle
    /// </summary>
    private float GetRegionMass(EntityUid uid, MapGridComponent grid, Vector2i centerTile, float radius, out int tileCount)
    {
        tileCount = 0;
        var mass = 0f;
        _regionTiles.Clear();
        var min = new Vector2i(int.MaxValue, int.MaxValue);
        var max = new Vector2i(int.MinValue, int.MinValue);

        foreach (var tileRef in _mapSystem.GetLocalTilesIntersecting(uid, grid, new Circle(centerTile, radius)))
        {
            var def = _turf.GetContentTileDefinition(tileRef);
            mass += def.Mass;
            tileCount++;

            var indices = tileRef.GridIndices;
            _regionTiles.Add(indices);
            min = Vector2i.ComponentMin(min, indices);
            max = Vector2i.ComponentMax(max, indices);
        }

        if (tileCount == 0)
            return mass;

        // one query for the whole region, then keep entities standing on one of its tiles
        _impactEnts.Clear();
        _lookup.GetLocalEntitiesIntersecting(uid, GetTileRangeBounds(grid, min, max), _impactEnts, ImpactLookupFlags);

        foreach (var ent in _impactEnts)
        {
            if (GetLocalTile(uid, grid, ent.Comp) is not { } tile || !_regionTiles.Contains(tile))
                continue;

            if (_physicsQuery.TryComp(ent, out var physics))
                mass += physics.FixturesMass;
        }

        _impactEnts.Clear();
        return mass;
    }

    /// <summary>
    /// Processes a zone of tiles around the impact point
    /// </summary>
    private void ProcessImpactZone(EntityUid uid, MapGridComponent grid, Vector2i centerTile, float energy, Vector2 dir, float radius)
    {
        _impactTiles.Clear();
        _impactTileIndex.Clear();
        var min = new Vector2i(int.MaxValue, int.MaxValue);
        var max = new Vector2i(int.MinValue, int.MinValue);

        foreach (var tileRef in _mapSystem.GetLocalTilesIntersecting(uid, grid, new Circle(centerTile, radius)))
        {
            var indices = tileRef.GridIndices;
            var distance = centerTile - indices;
            // Calculate distance-based energy falloff
            var distanceFactor = 1.0f - distance.Length / (radius + 1);
            var tileEnergy = energy * distanceFactor;
            var def = _turf.GetContentTileDefinition(tileRef);

            _impactTileIndex[indices] = _impactTiles.Count;
            _impactTiles.Add(new ImpactTileData(indices, tileEnergy, distanceFactor, def.Mass, true));
            min = Vector2i.ComponentMin(min, indices);
            max = Vector2i.ComponentMax(max, indices);
        }

        if (_impactTiles.Count == 0)
            return;

        // One query for the whole zone, then sort entities onto their tiles.
        _impactEnts.Clear();
        _lookup.GetLocalEntitiesIntersecting(uid, GetTileRangeBounds(grid, min, max), _impactEnts, ImpactLookupFlags);

        foreach (var localEnt in _impactEnts)
        {
            // only entities standing on a zone tile, not ones barely touching it
            if (GetLocalTile(uid, grid, localEnt.Comp) is not { } tile ||
                !_impactTileIndex.TryGetValue(tile, out var index))
            {
                continue;
            }

            // might've been destroyed by damage to something processed earlier
            if (TerminatingOrDeleted(localEnt) || EntityManager.IsQueuedForDeletion(localEnt))
                continue;

            var tileData = _impactTiles[index];

            if (_damageableQuery.TryComp(localEnt, out var damageable))
            {
                // Apply damage scaled by distance but capped to prevent gibbing
                var scaledDamage = tileData.Energy * _damageMultiplier;
                _impactDamage.DamageDict["Blunt"] = scaledDamage;
                _impactDamage.DamageDict["Structural"] = scaledDamage * _structuralDamage;

                _damageSys.ChangeDamage((localEnt, damageable), _impactDamage);
            }
            // might've been destroyed
            if (TerminatingOrDeleted(localEnt) || EntityManager.IsQueuedForDeletion(localEnt))
                continue;

            if (!_physicsQuery.TryComp(localEnt, out var physics))
                continue;

            // no breaking tiles under walls that haven't been destroyed
            if ((physics.BodyType & BodyType.Static) != 0
                && (physics.CollisionLayer & (int)CollisionGroup.Impassable) != 0)
            {
                _impactTiles[index] = tileData with { CanBreak = false };
            }
            else
            {
                var direction = dir * tileData.DistanceFactor;
                _throwing.TryThrow(localEnt, direction, physics, localEnt.Comp, direction.Length(), playSound: false);
                _thrownByImpact.Add(localEnt);
            }
        }

        _impactEnts.Clear();
        _brokenTiles.Clear();
        _sparkTiles.Clear();

        foreach (var tileData in _impactTiles)
        {
            // Mark tiles for spark effects
            if (tileData.Energy > _sparkEnergy && tileData.DistanceFactor > 0.7f && _random.Prob(_sparkChance))
                _sparkTiles.Add(tileData.Tile);

            // Mark tiles for breaking
            if (tileData.CanBreak && tileData.Energy > tileData.Mass * _tileBreakEnergyMultiplier)
                _brokenTiles.Add((tileData.Tile, Tile.Empty));
        }

        // Only proceed with effects if the entity still exists
        if (TerminatingOrDeleted(uid))
            return;

        // Break tiles
        if (_brokenTiles.Count > 0)
            _mapSystem.SetTiles(uid, grid, _brokenTiles);

        if (TerminatingOrDeleted(uid))
            return;

        // Spawn spark effects
        foreach (var tile in _sparkTiles)
        {
            var coords = _mapSystem.GridTileToLocal(uid, grid, tile);
            SpawnAttachedTo(_sparkEffect, coords);
        }
    }

    /// <summary>
    /// Check whether this impact should be logged to admins.
    /// Used to prevent spamming logs.
    /// </summary>
    private bool CheckShouldLog(EntityUid uid)
    {
        return !(_impactedAt.TryGetValue(uid, out var time) && _gameTiming.CurTime < time + _adminLogSpacing);
    }
}
