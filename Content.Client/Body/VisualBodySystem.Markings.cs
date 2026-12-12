using Content.Client.DisplacementMap;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;
using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Client.Body;

public sealed partial class VisualOrganMarkingsVisualizer : VisualizerSystem<VisualOrganMarkingsComponent>
{
    [Dependency] private DisplacementMapSystem _displacement = default!;
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    // no Entity<T> for you I guess
    protected override void OnAppearanceChange(EntityUid uid, VisualOrganMarkingsComponent visuals, ref AppearanceChangeEvent args)
    {
        var clientComp = EnsureComp<VisualBodyClientComponent>(uid);

        if (!args.TryGetData<Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>>>(VisualOrganKeys.MarkingsDisplacement, out var displacement))
            displacement = new();

        args.TryGetData<HumanoidVisualLayers?>(VisualOrganKeys.Layer, out var layer);
        args.TryGetData<NetEntity?>(VisualOrganKeys.Body, out var body);

        if (!args.TryGetData<List<Marking>>(VisualOrganKeys.Markings, out var markings))
            markings = new List<Marking>();

        if (!args.TryGetData<List<Marking>>(VisualOrganKeys.CensorMarkings, out var censorMarkings))
            censorMarkings = new List<Marking>();

        if (!args.TryGetData<HashSet<HumanoidVisualLayers>>(VisualOrganKeys.HiddenLayers, out var hidden))
            hidden = new();

        args.TryGetData<bool>(VisualOrganKeys.ForceUpdate, out var forceUpdate);
        if (forceUpdate)
            AppearanceSystem.SetData(uid, VisualOrganKeys.ForceUpdate, false);

        if (layer == null)
            return;

        var bodyEnt = GetEntity(body);

        if (bodyEnt != null && bodyEnt != EntityUid.Invalid)
        {
            RemoveMarkings(uid, bodyEnt.Value, clientComp.AppliedMarkingsByTarget);
            ApplyMarkings(bodyEnt.Value, clientComp.AppliedMarkingsByTarget, layer, markings, censorMarkings, hidden, displacement);
        }
    }

    /// <summary>
    ///     Adds the markings associated with a specific organ to the sprite layers of a body.
    /// </summary>
    /// <param name="ent">An organ with markings applied to it.</param>
    /// <param name="target">The visual body entity containing this organ.</param>
    private void ApplyMarkings(Entity<SpriteComponent?> target,
        Dictionary<EntityUid, List<Marking>> appliedMarkingsByTarget,
        Enum layer,
        List<Marking> markings,
        List<Marking> censorMarkings,
        HashSet<HumanoidVisualLayers> hiddenLayers,
        Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>> markingsDisplacement)
    {
        var sublayers = hiddenLayers
                .OfType<HumanoidVisualLayers>()
                .SelectMany(HumanoidVisualLayersExtension.Sublayers)
                .ToList();

        hiddenLayers.UnionWith(sublayers.Cast<HumanoidVisualLayers>());

        if (!Resolve(target, ref target.Comp))
            return;

        var applied = new List<Marking>();
        foreach (var marking in AllMarkings(markings, censorMarkings))
        {
            if (!_marking.TryGetMarking(marking, out var proto))
                continue;

            if (!SpriteSystem.LayerMapTryGet(target, proto.BodyPart, out var organIndex, true))
                continue;

            DisplacementDataPrototype? displacementDataPrototype = null;
            if (markingsDisplacement.TryGetValue(proto.BodyPart, out var displacement))
                ProtoMan.TryIndex(displacement, out displacementDataPrototype);

            // Add the marking's layers to the target's sprite
            ApplyMarkingLayers(target, organIndex, marking, proto, displacementDataPrototype?.Displacement);
            applied.Add(marking);

            UpdateMarkingLayerVisibility(proto, target, !hiddenLayers.Contains(proto.BodyPart));
        }

        appliedMarkingsByTarget[target.Owner] = applied;
    }

    private IEnumerable<Marking> AllMarkings(List<Marking> markings, List<Marking> censorMarkings)
    {
        foreach (var marking in markings)
        {
            yield return marking;
        }

        var censorNudity = _cfg.GetCVar(CCVars.AccessibilityClientCensorNudity) || _cfg.GetCVar(CCVars.AccessibilityServerCensorNudity);
        if (!censorNudity)
            yield break;

        foreach (var marking in censorMarkings)
        {
            yield return marking;
        }
    }


    /// <summary>
    ///     Add sprite layers over a sprite layer of the target entity from a marking prototype.
    /// </summary>
    /// <param name="target">The entity to apply the marking.</param>
    /// <param name="baseLayerIndex">The index of the base layer on the entity's sprite stack.</param>
    /// <param name="markingConfig">The marking's configuration data.</param>
    /// <param name="markingProto">The marking prototype to add.</param>
    /// <param name="displacement">Optional displacement data associated with this marking.</param>
    private void ApplyMarkingLayers(Entity<SpriteComponent?> target,
        int baseLayerIndex,
        Marking markingConfig,
        MarkingPrototype markingProto,
        DisplacementData? displacement = null)
    {
        if (!Resolve(target, ref target.Comp) || !SpriteSystem.LayerExists(target, baseLayerIndex))
            return;

        var numDisplacements = 0;
        for (var markingLayer = 0; markingLayer < markingProto.Sprites.Count; markingLayer++)
        {
            ApplyMarkingLayer(
                target,
                markingLayer,
                baseLayerIndex,
                markingConfig,
                markingProto,
                ref numDisplacements,
                displacement);
        }
    }

    /// <summary>
    ///     Applies a single layer of a marking prototype on a target's sprite layer stack, adding the layer if needed.
    /// </summary>
    /// <param name="target">The target entity.</param>
    /// <param name="markingLayer">The index of the marking layer to add.</param>
    /// <param name="baseLayerIndex">The sprite layer index of the base layer to apply the marking to.</param>
    /// <param name="markingConfig">The marking's configuration data.</param>
    /// <param name="markingProto">The marking prototype.</param>
    /// <param name="numDisplacements">How many displacements have been applied so far.</param>
    /// <param name="displacement">Displacement data associated with this marking.</param>
    private void ApplyMarkingLayer(Entity<SpriteComponent?> target,
        int markingLayer,
        int baseLayerIndex,
        Marking markingConfig,
        MarkingPrototype markingProto,
        ref int numDisplacements,
        DisplacementData? displacement = null)
    {
        if (!Resolve(target, ref target.Comp)
            || !markingProto.Sprites.TryGetValue(markingLayer, out var layerData)
            || !SpriteSystem.TryGetLayer(target, baseLayerIndex, out var baseLayer, true))
            return;

        // - The +1 ensures that marking layers are added on top of the base organ.
        var spriteLayerIndex = baseLayerIndex + markingLayer + 1;

        // Add the marking layer to the target entity, if the target doesn't have it yet
        var spriteLayer = EnsureTargetLayer(
            target,
            markingProto,
            layerData,
            newLayerIndex: spriteLayerIndex + numDisplacements,
            visible: baseLayer.Visible);

        UpdateLayerColor(target, markingConfig, markingLayer, spriteLayer);

        // Apply displacements
        if (displacement != null && markingProto.CanBeDisplaced)
        {
            var layerId = layerData.GetLayerID(markingProto.ID);
            var spriteTarget = (target.Owner, target.Comp);

            _displacement.TryAddDisplacement(
                displacement,
                spriteTarget,
                // Similar logic as above, but this makes the displacement layer go below the
                // original sprite. So it should be all the displacements, then all the sprite layers on top
                spriteLayerIndex,
                layerId,
                out _
            );

            numDisplacements++;
        }

        // Apply shaders
        if (layerData.Shader != null)
        {
            // TODO: fix this when LayerSetShader is moved out of component
            target.Comp.LayerSetShader(spriteLayerIndex + numDisplacements, layerData.Shader);
        }
    }

    /// <summary>
    ///     Gets the target layer off of an entity, otherwise adds the marking layer
    ///     to the target entity, if the target doesn't have it yet
    /// </summary>
    /// <param name="target">The target entity.</param>
    /// <param name="markingProto">The marking prototype.</param>
    /// <param name="layerData">The data associated with this layer.</param>
    /// <param name="newLayerIndex">The index that this layer should be found in.</param>
    /// <param name="visible">Whether or not this layer should be visible.</param>
    /// <returns>The index of the sprite layer associated with this marking layer.</returns>
    private int EnsureTargetLayer(Entity<SpriteComponent?> target,
        MarkingPrototype markingProto,
        MarkingLayerData layerData,
        int newLayerIndex,
        bool visible)
    {
        var layerId = layerData.GetLayerID(markingProto.ID);
        var sprite = layerData.Sprite;

        if (!SpriteSystem.LayerMapTryGet(target, layerId, out var spriteLayer, false))
        {
            spriteLayer = SpriteSystem.AddLayer(target, sprite, newLayerIndex);
            SpriteSystem.LayerMapSet(target, layerId, spriteLayer);
            SpriteSystem.LayerSetSprite(target, layerId, sprite);
            SpriteSystem.LayerSetVisible(target, spriteLayer, visible);
        }

        return spriteLayer;
    }

    /// <summary>
    ///     Sets the color of a layer according to marking preference data.
    /// </summary>
    /// <param name="target">The target entity.</param>
    /// <param name="markingConfig">The marking's configuration data.</param>
    /// <param name="markingLayer">The index of the layer in the marking prototype.</param>
    /// <param name="spriteLayer">The index of the sprite layer associated with this marking layer.</param>
    private void UpdateLayerColor(Entity<SpriteComponent?> target,
        Marking markingConfig,
        int markingLayer,
        int spriteLayer)
    {
        var layerColor = markingLayer < markingConfig.MarkingColors?.Count
            ? markingConfig.MarkingColors[markingLayer]
            : Color.White;

        SpriteSystem.LayerSetColor(target, spriteLayer, layerColor);
    }

    /// <summary>
    ///     Removes the sprite layers for every marking applied to an organ.
    /// </summary>
    /// <param name="ent">An organ with markings applied to it.</param>
    /// <param name="target">The visual body of the entity.</param>
    public void RemoveMarkings(EntityUid uid, Entity<SpriteComponent?> target, Dictionary<EntityUid, List<Marking>>? appliedMarkingsByTarget = null)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (appliedMarkingsByTarget == null)
        {
            if (!TryComp<VisualBodyClientComponent>(uid, out var clientComponent))
                return;

            appliedMarkingsByTarget = clientComponent.AppliedMarkingsByTarget;
        }

        if (!appliedMarkingsByTarget.Remove(target.Owner, out var appliedMarkings))
            return;

        foreach (var marking in appliedMarkings)
        {
            if (!_marking.TryGetMarking(marking, out var proto))
                continue;

            RemoveMarkingSpriteLayers(target, proto);
        }
    }

    /// <summary>
    ///     Removes all sprite layers associated with a certain marking prototype from an entity.
    /// </summary>
    /// <param name="target">The target entity.</param>
    /// <param name="proto">The marking prototype.</param>
    private void RemoveMarkingSpriteLayers(Entity<SpriteComponent?> target, MarkingPrototype proto)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        foreach (var layer in proto.Sprites)
        {
            var layerId = layer.GetLayerID(proto.ID);
            RemoveMarkingSprite(target, layerId, proto);
        }
    }

    /// <summary>
    ///     Removes a single layer associated with a marking prototype from an entity.
    /// </summary>
    /// <param name="target">The target entity.</param>
    /// <param name="layerId">The ID of the layer to remove.</param>
    /// <param name="proto">THe marking prototype.</param>
    private void RemoveMarkingSprite(Entity<SpriteComponent?> target, string layerId, MarkingPrototype proto)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        // If this marking is one that can be displaced, we need to remove the displacement as well; otherwise
        // altering a marking at runtime can lead to the renderer falling over.
        // The Vulps must be shaved.
        // (https://github.com/space-wizards/space-station-14/issues/40135).
        if (proto.CanBeDisplaced)
            _displacement.EnsureDisplacementIsNotOnSprite((target, target.Comp), layerId);

        if (!SpriteSystem.LayerMapTryGet(target, layerId, out var index, false))
            return;

        SpriteSystem.LayerMapRemove(target, layerId);
        SpriteSystem.RemoveLayer(target, index);
    }

    /// <summary>
    ///     Update the visibility of a marking prototype.
    /// </summary>
    /// <param name="proto">The marking prototype.</param>
    /// <param name="body">The entity with this marking.</param>
    /// <param name="visible">The visibility of this marking.</param>
    private void UpdateMarkingLayerVisibility(MarkingPrototype proto, EntityUid body, bool visible)
    {
        foreach (var layer in proto.Sprites)
        {
            var layerId = layer.GetLayerID(proto.ID);

            // Not logging, can be called on initialization before the body's sprites are setup!
            if (SpriteSystem.LayerMapTryGet(body, layerId, out var index, logMissing: false))
                SpriteSystem.LayerSetVisible(body, index, visible);
        }
    }
}
