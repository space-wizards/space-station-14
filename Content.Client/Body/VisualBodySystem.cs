using System.Linq;
using Content.Client.DisplacementMap;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Body;

//
// Nubody Layers
// =============
//
// OVERVIEW
//
// Layers are ordered like a tree. The root ordering is defined in the
// BaseSpeciesLayers prototype and describes every base layer that can appear on a body.
// These base layers are ordered, and must stay in that order even when not all of
// them are present.
//
// Every visible organ has a main base layer, such as the chest layer for the torso organ.
// Not every base layer has an organ. For example, the tail is
// not an organ but still has a dedicated layer. These layers exist to order clothing
// and markings.
//
// More layers can be added if a species requires them, they should be kept inside their category.
// They will need to be added to BaseSpeciesLayers, HumanoidVisualLayers, and HumanoidVisualLayersExtension.Sublayers().
//
// Sprites exist on both the body entity and each organ entity:
//   - The body always inherits all of BaseSpeciesLayers, since it may need to
//     display any layer.
//   - An organ only needs the layers it will actually use.
//
//
// ORGAN LAYERS
//
// Each organ should define either one main organ layer or none in YAML. For example,
// a torso starts with only the chest layer. This layer must match
// VisualOrganComponent.Layer.
//
// Layers that depend on the main layer are then added with
// HumanoidVisualLayersExtension.Sublayers() inside TryInitLayers().
// Dependent layers must always sit below the main layer in the BaseSpeciesLayers
// ordering.
//
// Markings may only use layers that their organ has declared as dependent layers.
//
//
// ANCHOR LAYERS
//
// Many of the layers added to an organ are never textured themselves. On a torso,
// the chest layer displays the chest sprite, but layers such as tail are unused.
// They exist purely as anchors, so markings and damage overlays can attach their
// own layers to them.
//
// To add a layer:
//   1. Find the index of the parent layer. This might be 0 if it hangs off the
//      main layer, or 2-3 if it hangs off something like the tail layer.
//   2. Increment that index by one.
//   3. Insert the new layer at the new index, which bumps every layer above it up by one.
//   4. If needed repeat step 2 and 3 for as many layers as the system needs.
//
// This guarantees that marking and damage layers are drawn directly on top of
// the organ they belong to.
//
// Core layers from BaseSpeciesLayers must never be removed. Layers added on top
// of them can be removed and each system should be able to fully cleanup the layers added by them.
//
// The result of this anchoring is that the layers on a torso may look like this:
//
//     Chest Layer
//     |   |-- Chest marking 1
//     |   |-- Chest marking 2
//     |   |-- Chest Brute damage overlay
//     |   |-- Chest Burn damage overlay
//     |-- UndergarmentBottom Layer
//     |   |-- UndergarmentBottom marking 1
//     |-- UndergarmentTop Layer
//     |-- Overlay Layer
//     |-- Tail Layer
//         |-- Tail marking 1
//
//
// APPLYING VISUALS
//
// Layers and textures are applied to both the body and the organ using the pattern:
//
//     ApplyVisual(Entity<Comp> ent, Entity<SpriteComp?> target)
//
// The target is either the body or the organ. The function finds the layers it
// needs to change by key. Do not use indices, as they can change whenever another
// system adds more layers.
//
// Each system should also provide an ApplyOrganVisual(Entity<Comp> ent) wrapper
// which does a TryComp for the organ's sprite, then calls
// ApplyVisual(ent, (ent.Owner, sprite)).
//
// TODO: VisualBodyComp stuff should always happen first. The ordering of the other comps should also be deterministic and definable.
// TODO: Split this file out, each comp should be one file.
//

public sealed partial class VisualBodySystem : SharedVisualBodySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private DisplacementMapSystem _displacement = default!;
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VisualOrganComponent, OrganGotInsertedEvent>(OnOrganGotInserted);
        SubscribeLocalEvent<VisualOrganComponent, OrganGotRemovedEvent>(OnOrganGotRemoved);
        SubscribeLocalEvent<VisualOrganComponent, AfterAutoHandleStateEvent>(OnOrganState);

        SubscribeLocalEvent<VisualOrganMarkingsComponent, OrganGotInsertedEvent>(OnMarkingsGotInserted);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, OrganGotRemovedEvent>(OnMarkingsGotRemoved);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, AfterAutoHandleStateEvent>(OnMarkingsState);

        SubscribeLocalEvent<VisualOrganMarkingsComponent, BodyRelayedEvent<HumanoidLayerVisibilityChangedEvent>>(OnMarkingsChangedVisibility);

        Subs.CVar(_cfg, CCVars.AccessibilityClientCensorNudity, OnCensorshipChanged, true);
        Subs.CVar(_cfg, CCVars.AccessibilityServerCensorNudity, OnCensorshipChanged, true);
    }

    private void OnCensorshipChanged(bool value)
    {
        var query = AllEntityQuery<OrganComponent, VisualOrganMarkingsComponent>();
        while (query.MoveNext(out var ent, out var organComp, out var markingsComp))
        {
            RemoveOrganMarkings((ent, markingsComp));
            ApplyOrganMarkings((ent, markingsComp));

            if (organComp.Body is not { } body)
                continue;

            RemoveMarkings((ent, markingsComp), body);
            ApplyMarkings((ent, markingsComp), body);
        }
    }

    [SubscribeLocalEvent]
    private void OnCompStartup(Entity<VisualOrganComponent> ent, ref ComponentStartup args)
    {
        TryInitLayers(ent);
        ApplyOrganVisual(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        ApplyVisual(ent, body);

        ent.Comp.OrganInitialized = true;
    }

    /// <summary>
    /// This sets up the initial layers on an organ using <see cref="VisualOrganComponent.Layer"> and
    /// <see cref="HumanoidVisualLayersExtension.Sublayers">.
    /// </summary>
    /// <param name="ent"> The organ without setup layers </param>
    /// <returns> false if sprite comp not present or <see cref="VisualOrganComponent.Layer"> is not a <see cref="HumanoidVisualLayers">. </returns>
    private bool TryInitLayers(Entity<VisualOrganComponent> ent)
    {
        if (ent.Comp.Layer is not HumanoidVisualLayers layer)
            return false;

        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return false;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), ent.Comp.Layer, out var baseIndex, false))
        {
            if (!_sprite.TryGetLayer((ent.Owner, sprite), 0, out _, false))
                _sprite.AddBlankLayer((ent.Owner, sprite), index: 0);
            _sprite.LayerMapSet((ent.Owner, sprite), ent.Comp.Layer, 0);
        }

        var layerIndex = baseIndex;

        foreach (var subLayer in HumanoidVisualLayersExtension.Sublayers(layer))
        {
            if (_sprite.LayerMapTryGet((ent.Owner, sprite), subLayer, out var index, false))
            {
                layerIndex = index;
                continue;
            }
            layerIndex++;
            _sprite.AddBlankLayer((ent.Owner, sprite), index: layerIndex);
            _sprite.LayerMapSet((ent.Owner, sprite), subLayer, layerIndex);
        }
        return true;
    }

    private void OnOrganGotInserted(Entity<VisualOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        ApplyVisual(ent, args.Target);
    }

    private void OnOrganGotRemoved(Entity<VisualOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        RemoveVisual(ent, args.Target);

        if (ent.Comp.RemoveOverlayOnDropped)
            RemoveVisual(ent, ent, true);
    }

    private void OnOrganState(Entity<VisualOrganComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        ApplyOrganVisual(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        RemoveVisual(ent, body);
        ApplyVisual(ent, body);
    }

    private void ApplyVisual(Entity<VisualOrganComponent> ent, Entity<SpriteComponent?> target)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!_sprite.LayerMapTryGet(target, ent.Comp.Layer, out var index, true))
            return;

        _sprite.LayerSetData(target, index, ent.Comp.Data);

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        var displacement = ent.Comp.Displacement;
        if (displacement != null && ProtoMan.Resolve(displacement, out var displacementProto))
        {
            _displacement.TryAddDisplacement(displacementProto.Displacement,
                targetSprite,
                index,
                ent.Comp.Layer,
                out _);
        }

        if (displacement == null)
        {
            _displacement.EnsureDisplacementIsNotOnSprite((target, Comp<SpriteComponent>(target)), ent.Comp.Layer);
        }
    }

    private void ApplyOrganVisual(Entity<VisualOrganComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), ent.Comp.Layer, out _, true))
            return;

        ApplyVisual(ent, (ent.Owner, sprite));
    }

    private void RemoveVisual(Entity<VisualOrganComponent> ent, EntityUid target, bool resetSprite = false)
    {
        if (!_sprite.LayerMapTryGet(target, ent.Comp.Layer, out var index, true))
            return;

        if (resetSprite && ent.Comp.ItemState != null)
            _sprite.LayerSetRsiState(target, index, new RSI.StateId(ent.Comp.ItemState));
        else
            _sprite.LayerSetRsiState(target, index, RSI.StateId.Invalid);

        _displacement.EnsureDisplacementIsNotOnSprite((target, Comp<SpriteComponent>(target)), ent.Comp.Layer);
    }

    [SubscribeLocalEvent]
    private void OnCompStartup(Entity<VisualOrganMarkingsComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<VisualOrganComponent>(ent, out var visual))
            TryInitLayers((ent.Owner, visual));

        ApplyOrganMarkings(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        ApplyMarkings(ent, body);

        ent.Comp.OrganInitialized = true;
    }

    private void OnMarkingsGotInserted(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        ApplyOrganMarkings(ent);
        ApplyMarkings(ent, args.Target);
    }

    private void OnMarkingsGotRemoved(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        RemoveMarkings(ent, args.Target);

        if (ent.Comp.RemoveOverlayOnDropped)
            RemoveOrganMarkings(ent);
    }

    private void OnMarkingsState(Entity<VisualOrganMarkingsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!ent.Comp.OrganInitialized)
            return;

        RemoveOrganMarkings(ent);
        ApplyOrganMarkings(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        RemoveMarkings(ent, body);
        ApplyMarkings(ent, body);
    }

    protected override void SetOrganColor(Entity<VisualOrganComponent> ent, Color color)
    {
        base.SetOrganColor(ent, color);

        ApplyOrganVisual(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        ApplyVisual(ent, body);
    }

    protected override void SetOrganMarkings(Entity<VisualOrganMarkingsComponent> ent, Dictionary<HumanoidVisualLayers, List<Marking>> markings, Dictionary<HumanoidVisualLayers, DisplacementData> displacement)
    {
        base.SetOrganMarkings(ent, markings, displacement);

        if (!ent.Comp.OrganInitialized)
            return;

        RemoveOrganMarkings(ent);
        ApplyOrganMarkings(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        RemoveMarkings(ent, body);
        ApplyMarkings(ent, body);
    }

    protected override void SetOrganAppearance(Entity<VisualOrganComponent> ent, PrototypeLayerData data, ProtoId<DisplacementDataPrototype>? displacement)
    {
        base.SetOrganAppearance(ent, data, displacement);

        ApplyOrganVisual(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        ApplyVisual(ent, body);
    }

    private IEnumerable<Marking> AllMarkings(Entity<VisualOrganMarkingsComponent> ent)
    {
        foreach (var markings in ent.Comp.Markings.Values)
        {
            foreach (var marking in markings)
            {
                yield return marking;
            }
        }

        var censorNudity = _cfg.GetCVar(CCVars.AccessibilityClientCensorNudity) || _cfg.GetCVar(CCVars.AccessibilityServerCensorNudity);
        if (!censorNudity)
            yield break;

        var group = ProtoMan.Index(ent.Comp.MarkingData.Group);
        foreach (var layer in ent.Comp.MarkingData.Layers)
        {
            if (!group.Limits.TryGetValue(layer, out var layerLimits))
                continue;

            if (layerLimits.NudityDefault.Count < 1)
                continue;

            var markings = ent.Comp.Markings.GetValueOrDefault(layer) ?? [];
            if (markings.Any(marking => _marking.TryGetMarking(marking, out var proto) && proto.BodyPart == layer))
                continue;

            foreach (var marking in layerLimits.NudityDefault)
            {
                if (!ProtoMan.Resolve(marking, out var proto))
                    continue;

                yield return proto.AsMarking();
            }
        }
    }

    private void ApplyOrganMarkings(Entity<VisualOrganMarkingsComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite) || !TryComp<VisualOrganComponent>(ent, out var visual))
            return;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), visual.Layer, out _, true))
            return;

        ApplyMarkings(ent, (ent.Owner, sprite));
    }

    private void RemoveOrganMarkings(Entity<VisualOrganMarkingsComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        RemoveMarkings(ent, (ent.Owner, sprite));
    }

    /// <summary>
    ///     Adds the markings associated with a specific organ to the sprite layers of a body.
    /// </summary>
    /// <param name="ent">An organ with markings applied to it.</param>
    /// <param name="target">The visual body entity containing this organ.</param>
    private void ApplyMarkings(Entity<VisualOrganMarkingsComponent> ent, Entity<SpriteComponent?> target)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        var applied = new List<Marking>();
        foreach (var marking in AllMarkings(ent))
        {
            if (!_marking.TryGetMarking(marking, out var proto))
                continue;

            if (!_sprite.LayerMapTryGet(target, proto.BodyPart, out var organIndex, true))
                continue;

            // Get displacement data for this marking, if there is any
            ent.Comp.MarkingsDisplacement.TryGetValue(proto.BodyPart, out var displacement);

            // Add the marking's layers to the target's sprite
            ApplyMarkingLayers(target, organIndex, marking, proto, displacement);
            applied.Add(marking);
        }

        ent.Comp.AppliedMarkingsByTarget[target.Owner] = applied;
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
        if (!Resolve(target, ref target.Comp) || !_sprite.LayerExists(target, baseLayerIndex))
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
            || !_sprite.TryGetLayer(target, baseLayerIndex, out var baseLayer, true))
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

        if (!_sprite.LayerMapTryGet(target, layerId, out var spriteLayer, false))
        {
            spriteLayer = _sprite.AddLayer(target, sprite, newLayerIndex);
            _sprite.LayerMapSet(target, layerId, spriteLayer);
            _sprite.LayerSetSprite(target, layerId, sprite);
            _sprite.LayerSetVisible(target, spriteLayer, visible);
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

        _sprite.LayerSetColor(target, spriteLayer, layerColor);
    }

    /// <summary>
    ///     Removes the sprite layers for every marking applied to an organ.
    /// </summary>
    /// <param name="ent">An organ with markings applied to it.</param>
    /// <param name="target">The visual body of the entity.</param>
    private void RemoveMarkings(Entity<VisualOrganMarkingsComponent> ent, Entity<SpriteComponent?> target)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (!ent.Comp.AppliedMarkingsByTarget.Remove(target.Owner, out var appliedMarkings))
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

        if (!_sprite.LayerMapTryGet(target, layerId, out var index, false))
            return;

        _sprite.LayerMapRemove(target, layerId);
        _sprite.RemoveLayer(target, index);
    }

    private void OnMarkingsChangedVisibility(Entity<VisualOrganMarkingsComponent> ent, ref BodyRelayedEvent<HumanoidLayerVisibilityChangedEvent> args)
    {
        if (!ent.Comp.HideableLayers.Contains(args.Args.Layer))
            return;

        // This hurts.
        args.Args = args.Args with { ShouldHide = true };

        foreach (var markings in ent.Comp.Markings.Values)
        {
            foreach (var marking in markings)
            {
                if (!_marking.TryGetMarking(marking, out var proto))
                    continue;

                if (proto.BodyPart != args.Args.Layer
                    && !(ent.Comp.DependentHidingLayers.TryGetValue(args.Args.Layer, out var dependent)
                        && dependent.Contains(proto.BodyPart)))
                    continue;

                var bodyEnt = args.Body.Owner;
                var visible = args.Args.Visible;
                UpdateMarkingLayerVisibility(proto, bodyEnt, visible);
            }
        }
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
            if (_sprite.LayerMapTryGet(body, layerId, out var index, logMissing: false))
                _sprite.LayerSetVisible(body, index, visible);
        }
    }
}
