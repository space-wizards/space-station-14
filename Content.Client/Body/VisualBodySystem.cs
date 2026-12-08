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
// Nubody Layers:
// Nubody layers work kinda like a tree for ordering, there are the base branches that are set in the BaseSpeciesLayers proto type.
// This is the core ordering for layers which go on a body.
// Organ sprites are on both the body entity and the organ entity.
// The body will always inherit BaseSpeciesLayers as it will potentially need to show every layer.
// Individual organs only need to have the layers which they will use.
// Each organ should have either one layer, its main layer or have none. For example, a torso should start with only the chest layer.
// Then using <see cref="HumanoidVisualLayersExtension.Sublayers"> the layers which would be dependant on the main layer are added.
// Dependent layers should always be below the main layer in the BaseSpeciesLayers ordering.
// The layers like this are added in TryInitLayers().
// Markings should only use layers which their organ has marked as a dependent layer.
//
// These organ layers that are added are often not used for textures,
// for example, on a torso, the chest layer will be used to show the chest sprite. The other layers like tail, will not be used.
// Instead they are used as anchors for the markings and damage overlay to add their own layers.
// When adding a layer, the index of the parent layer is found,
// this would be 0 if it is off the main layer or maybe 2 or 3 if it off something like the tail layer.
// The index is incremented by one and a new layer is added at that index, this bumps all the layers above it by one.
// The ensures that layers for markings and damage are applied directly on top of their organs.
// While the core layers from BaseSpeciesLayers should never be removed, these layers are free to be removed by their own systems.
//
// To apply layers and textures to both the body and the organ an ApplyVisual(Entity<Comp> ent, Entity<SpriteComp> target) pattern is used.
// The target will either be the body or the organ. This function will find the layers it wants to change by key.
// There should be an ApplyOrganVisual(Entity<Comp> ent) wrapper for this function. This function will TryComp for the sprite of the organ.
// Then call ApplyVisual(ent, (ent.Owner, sprite)).
//
// Each system which adds overlays should be able to clean up the layers it added, and remove them if needed.
//
// TODO: VisualBodyComp, VisualOrganMarkingsComponent, and OrganDamageVisualsComponent should share an interface.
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
    }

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
        ApplyVisual(ent, args.Target);
    }

    private void OnOrganGotRemoved(Entity<VisualOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        RemoveVisual(ent, args.Target);

        if (ent.Comp.RemoveOverlayOnDropped)
            RemoveVisual(ent, ent, true);
    }

    private void OnOrganState(Entity<VisualOrganComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ApplyOrganVisual(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body)
            return;

        RemoveVisual(ent, body);
        ApplyVisual(ent, body);
    }

    private void ApplyVisual(Entity<VisualOrganComponent> ent, EntityUid target)
    {
        if (!_sprite.LayerMapTryGet(target, ent.Comp.Layer, out var index, true))
            return;

        _sprite.LayerSetData(target, index, ent.Comp.Data);

        var displacement = ent.Comp.Displacement;
        if (displacement != null && ProtoMan.Resolve(displacement, out var displacementProto))
        {
            _displacement.TryAddDisplacement(displacementProto.Displacement,
                (target, Comp<SpriteComponent>(target)),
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

        var target = new Entity<SpriteComponent?>(ent.Owner, sprite);
        if (_sprite.LayerMapTryGet(target, ent.Comp.Layer, out var index, false))
        {
            _sprite.LayerSetData(target, index, ent.Comp.Data);
            return;
        }

        if (sprite.AllLayers.Count() != 1)
            return;

        _sprite.LayerSetData(target, 0, ent.Comp.Data);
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

    private void OnMarkingsGotInserted(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotInsertedEvent args)
    {
        ApplyOrganMarkings(ent);
        ApplyMarkings(ent, args.Target);
    }

    private void OnMarkingsGotRemoved(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotRemovedEvent args)
    {
        RemoveMarkings(ent, args.Target);

        if (ent.Comp.RemoveOverlayOnDropped)
            RemoveOrganMarkings(ent);
    }

    private void OnMarkingsState(Entity<VisualOrganMarkingsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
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

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), visual.Layer, out _, false)
            && !TryInitLayers((ent.Owner, visual)))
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

        ent.Comp.AppliedMarkingsByTarget[target.Owner] = applied; // Offbrand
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
