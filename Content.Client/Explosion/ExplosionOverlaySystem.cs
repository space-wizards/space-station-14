using Content.Shared.Explosion;
using Content.Shared.Explosion.Components;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameStates;
using Robust.Shared.Graphics.RSI;

namespace Content.Client.Explosion;

/// <summary>
/// This system is responsible for showing the client-side explosion effects (light source & fire-overlay). The
/// fire overlay code is just a bastardized version of the atmos plasma fire overlay and uses the same texture.
/// </summary>
public sealed partial class ExplosionOverlaySystem : EntitySystem
{
    [Dependency] private IResourceCache _resCache = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private SharedPointLightSystem _lights = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        _overlayMan.AddOverlay(new ExplosionOverlay(_appearance));
    }

    /// <summary>
    /// Handles updating the visual state of the explosion by updating the list of tiles and the explosion parameters.
    /// </summary>
    /// <param name="ent">Ent with a <see cref="ExplosionVisualsComponent"/></param>
    /// <param name="args"><see cref="ComponentHandleState"/> event arguments.</param>
    [SubscribeLocalEvent]
    private void OnExplosionHandleState(Entity<ExplosionVisualsComponent> ent, ref ComponentHandleState args)
    {
        if (args.Current is not ExplosionVisualsState state)
            return;

        ent.Comp.Epicenter = state.Epicenter;
        ent.Comp.SpaceTiles = state.SpaceTiles;
        ent.Comp.Tiles.Clear();

        foreach (var (nent, data) in state.Tiles)
        {
            ent.Comp.Tiles[GetEntity(nent)] = data;
        }

        ent.Comp.Intensity = state.Intensity;
        ent.Comp.ExplosionType = state.ExplosionType;
        ent.Comp.SpaceMatrix = state.SpaceMatrix;
        ent.Comp.SpaceTileSize = state.SpaceTileSize;
    }

    /// <summary>
    /// Called when the <see cref="ExplosionVisualsComponent"/> is shutting down.
    /// Deletes the explosion light effect.
    /// </summary>
    /// <param name="ent">Ent with a <see cref="ExplosionVisualsComponent"/></param>
    /// <param name="args"><see cref="ComponentShutdown"/> event arguments.</param>
    [SubscribeLocalEvent]
    private void OnCompShutdown(Entity<ExplosionVisualsComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp(ent, out ExplosionVisualsTexturesComponent? textures) && !Deleted(textures.LightEntity))
            QueueDel(textures.LightEntity);
    }

    /// <summary>
    /// Called when the explosion visuals are started up.
    /// Sets up the light source and textures for the explosion effect.
    /// </summary>
    /// <param name="ent">Ent with a <see cref="ExplosionVisualsComponent"/></param>
    /// <param name="args"><see cref="ComponentStartup"/> event arguments.</param>
    [SubscribeLocalEvent]
    private void OnExplosionInit(Entity<ExplosionVisualsComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<ExplosionVisualsTexturesComponent>(ent);

        if (!ProtoMan.TryIndex(ent.Comp.ExplosionType, out ExplosionPrototype? type) ||
            !TryComp(ent, out ExplosionVisualsTexturesComponent? textures))
        {
            return;
        }

        // Map may have been deleted.
        if (_mapSystem.MapExists(ent.Comp.Epicenter.MapId))
        {
            // spawn in a client-side light source at the epicenter
            var lightEntity = Spawn("ExplosionLight", ent.Comp.Epicenter);
            var light = _lights.EnsureLight(lightEntity);

            _lights.SetRadius(lightEntity, ent.Comp.Intensity.Count, light);
            _lights.SetEnergy(lightEntity, ent.Comp.Intensity.Count, light);
            _lights.SetColor(lightEntity, type.LightColor, light);
            textures.LightEntity = lightEntity;
        }

        textures.FireColor = type.FireColor;
        textures.IntensityPerState = type.IntensityPerState;

        var fireRsi = _resCache.GetResource<RSIResource>(type.TexturePath).RSI;
        foreach (var state in fireRsi)
        {
            textures.FireFrames.Add(state.GetFrames(RsiDirection.South));
            if (textures.FireFrames.Count == type.FireStates)
                break;
        }
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        base.Shutdown();
        _overlayMan.RemoveOverlay<ExplosionOverlay>();
    }
}
