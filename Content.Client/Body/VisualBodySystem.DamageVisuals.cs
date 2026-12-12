using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DisplacementMap;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Body;

public sealed partial class VisualBodySystem
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Masked";
    private static readonly ProtoId<ShaderPrototype> DisplacedMaskedShader = "DisplacedMasked";

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private BloodstreamSystem _bloodstreamSystem = default!;

    [SubscribeLocalEvent]
    private void OnOrganState(Entity<OrganDamageVisualsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body))
            return;

        UpdateOrganOverlay(ent);

        UpdateOverlay(ent, body);
    }

    /// <summary>
    /// Resets the displacement on the overlay if it is changed.
    /// </summary>
    /// <param name="ent"> Organ </param>
    /// <param name="damageGroups"> New <see cref="OrganDamageVisualsComponent.DamageGroups"> </param>
    /// <param name="maskPath"> New <see cref="OrganDamageVisualsComponent.MaskPath"> </param>
    /// <param name="displacement"> New <see cref="OrganDamageVisualsComponent.Displacement"> </param>
    protected override void ChangeOrganDamageVisuals(Entity<OrganDamageVisualsComponent> ent,
        Dictionary<ProtoId<DamageGroupPrototype>, VisualOrganGroup> damageGroups,
        ResPath maskPath,
        ProtoId<DisplacementDataPrototype>? displacement)
    {
        var oldDisplacement = ent.Comp.Displacement;
        base.ChangeOrganDamageVisuals(ent, damageGroups, maskPath, displacement);

        var body = Comp<OrganComponent>(ent).Body;

        if (oldDisplacement != displacement && HasComp<DamageVisualsOnOrgansComponent>(body))
        {
            RemoveOrganLayers(ent);
            RemoveLayers(ent, body.Value);
        }

        UpdateOrganOverlay(ent);

        if (body != null)
            UpdateOverlay(ent, body.Value);
    }

    [SubscribeLocalEvent]
    private void OnDamageChange(Entity<DamageVisualsOnOrgansComponent> ent, ref DamageChangedEvent args)
    {
        if (!TryComp<BodyComponent>(ent, out var bodyComponent))
            return;

        // Pre calc for loop
        DamageSpecifier? damage = null;

        if (TryComp<DamageableComponent>(ent.Owner, out var damageableComponent))
            damage = _damageable.GetAllDamage((ent.Owner, damageableComponent));

        Color? color = null;

        if (TryComp<BloodstreamComponent>(ent.Owner, out var bloodstreamComponent) && _bloodstreamSystem.TryGetInitialBloodColor((ent.Owner, bloodstreamComponent), out var initialColor))
            color = initialColor;

        foreach (var organ in bodyComponent.Organs?.ContainedEntities ?? [])
        {
            if (!TryComp<OrganDamageVisualsComponent>(organ, out var organDamageVisualsComponent))
                continue;

            UpdateOrganOverlay((organ, organDamageVisualsComponent), damage, color);

            UpdateOverlay((organ, organDamageVisualsComponent), ent.Owner, damage, color);
        }
    }

    [SubscribeLocalEvent]
    private void OnOrganGotInserted(Entity<OrganDamageVisualsComponent> ent, ref OrganGotInsertedEvent args)
    {
        RemoveOrganLayers(ent);

        if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body))
            return;

        RemoveLayers(ent, args.Target);

        UpdateOverlay(ent, args.Target);
        UpdateOrganOverlay(ent);
    }

    [SubscribeLocalEvent]
    private void OnOrganGotRemoved(Entity<OrganDamageVisualsComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (Comp<OrganComponent>(ent).Body is { } body
            && HasComp<DamageVisualsOnOrgansComponent>(body))
            RemoveLayers(ent, args.Target);

        RemoveOrganLayers(ent);
        if (ent.Comp.RemoveOverlayOnDropped)
            return;

        // Pre calc as organ has already been removed from body
        DamageSpecifier? damage = null;

        if (TryComp<DamageableComponent>(args.Target, out var damageableComponent))
            damage = _damageable.GetAllDamage((args.Target, damageableComponent));

        Color? color = null;

        if (TryComp<BloodstreamComponent>(args.Target, out var bloodstreamComponent) && _bloodstreamSystem.TryGetInitialBloodColor((args.Target, bloodstreamComponent), out var initialColor))
            color = initialColor;

        UpdateOrganOverlay(ent, damage, color);
    }

    private bool SetupLayers(Entity<OrganDamageVisualsComponent> ent, Entity<SpriteComponent?> target)
    {
        if (!Resolve(target, ref target.Comp, false))
            return false;

        if (ent.Comp.LayersInitialized.Contains(target.Owner))
            return true;

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        var visualOrgan = Comp<VisualOrganComponent>(ent);
        var organLayer = visualOrgan.Layer;
        if (!_sprite.LayerMapTryGet(target, organLayer, out var baseIndex, false))
        {
            ApplyVisual((ent.Owner, visualOrgan), target.Owner);
            if (!_sprite.LayerMapTryGet(target, organLayer, out baseIndex, false))
                return false;
        }

        var layerIndex = baseIndex;

        foreach (var (group, data) in ent.Comp.DamageGroups)
        {
            layerIndex++;

            var maskLayerKey = $"{organLayer}-{group}-mask";
            var overlayLayerKey = $"{organLayer}-{group}-layer";

            _sprite.AddBlankLayer(targetSprite, layerIndex);
            _sprite.LayerMapSet(target, overlayLayerKey, layerIndex);
            if (data.Color is { } color)
                _sprite.LayerSetColor(target, overlayLayerKey, color);
            target.Comp.LayerSetShader(overlayLayerKey, Shader);

            SpriteSpecifier.Rsi rsi;
            if (visualOrgan.Data.RsiPath != null && visualOrgan.Data.State != null)
                rsi = new SpriteSpecifier.Rsi(new ResPath(visualOrgan.Data.RsiPath!), visualOrgan.Data.State!);
            else
                rsi = new SpriteSpecifier.Rsi(ent.Comp.MaskPath, organLayer.ToString());
            var maskLayerIdx = _sprite.AddLayer(target, rsi);
            _sprite.LayerMapSet(target, maskLayerKey, maskLayerIdx);
            var ok = _sprite.TryGetLayer(target, maskLayerIdx, out var maskLayer, true);

            if (ent.Comp.Displacement != null && ProtoMan.Resolve(ent.Comp.Displacement, out var displacementProto))
            {
                _displacement.TryAddDisplacement(
                    displacementProto.Displacement,
                    targetSprite,
                    layerIndex,
                    overlayLayerKey,
                    out _
                );

                _displacement.TryAddDisplacement(
                    displacementProto.Displacement,
                    targetSprite,
                    maskLayerIdx,
                    maskLayerKey,
                    out _
                );

                target.Comp.LayerSetShader(overlayLayerKey, DisplacedMaskedShader);
            }

            if (ent.Comp.Displacement == null)
            {
                _displacement.EnsureDisplacementIsNotOnSprite(
                    targetSprite,
                    overlayLayerKey
                );
                _displacement.EnsureDisplacementIsNotOnSprite(
                    targetSprite,
                    maskLayerKey
                );
            }

            DebugTools.Assert(ok);

            maskLayer!.CopyToShaderParameters = new SpriteComponent.CopyToShaderParameters(overlayLayerKey)
            {
                ParameterTexture = "uMask",
                ParameterUV = "uMaskUV",
            };
        }

        ent.Comp.LayersInitialized.Add(target.Owner);
        return true;
    }

    private void RemoveLayers(Entity<OrganDamageVisualsComponent> ent, Entity<SpriteComponent?> target)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (!ent.Comp.LayersInitialized.Remove(target.Owner))
            return;

        var visualOrgan = Comp<VisualOrganComponent>(ent);

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        foreach (var (group, data) in ent.Comp.DamageGroups)
        {
            var maskLayerKey = $"{visualOrgan.Layer}-{group}-mask";
            var overlayLayerKey = $"{visualOrgan.Layer}-{group}-layer";

            _displacement.EnsureDisplacementIsNotOnSprite(
                    targetSprite,
                    overlayLayerKey
                );
            _displacement.EnsureDisplacementIsNotOnSprite(
                targetSprite,
                maskLayerKey
            );

            _sprite.RemoveLayer(target, maskLayerKey, false);
            _sprite.RemoveLayer(target, overlayLayerKey, false);
        }
    }

    private void UpdateOverlay(Entity<OrganDamageVisualsComponent> ent, Entity<SpriteComponent?> target, DamageSpecifier? damage = null, Color? bloodColor = null)
    {
        if (!Resolve(target, ref target.Comp))
            return;

        if (!ent.Comp.LayersInitialized.Contains(target.Owner) && !SetupLayers(ent, target))
            return;

        if (damage == null)
        {
            if (TryComp<DamageableComponent>(target.Owner, out var damageableComponent))
                damage = _damageable.GetAllDamage((target.Owner, damageableComponent));
            else
                damage = new DamageSpecifier();
        }

        if (bloodColor == null && TryComp<BloodstreamComponent>(target.Owner, out var bloodstreamComponent) && _bloodstreamSystem.TryGetInitialBloodColor((target.Owner, bloodstreamComponent), out var initialColor))
        {
            bloodColor = initialColor;
        }

        var visualOrgan = Comp<VisualOrganComponent>(ent);

        foreach (var (group, data) in ent.Comp.DamageGroups)
        {
            var overlayLayerKey = $"{visualOrgan.Layer}-{group}-layer";

            damage.TryGetDamageInGroup(ProtoMan.Index(group), out var total);
            var thresholdIndex = data.Thresholds.BinarySearch(total);

            if (thresholdIndex < -1)
                thresholdIndex = ~thresholdIndex - 1;

            if (thresholdIndex == -1)
            {
                _sprite.LayerSetVisible(target, overlayLayerKey, false);
            }
            else
            {
                if (thresholdIndex >= data.Thresholds.Count)
                    thresholdIndex = data.Thresholds.Count - 1;

                _sprite.LayerSetRsi(target, overlayLayerKey, data.OverlayPath, new RSI.StateId($"{group}{thresholdIndex}"));
                _sprite.LayerSetVisible(target, overlayLayerKey, true);
            }

            if (!data.ColorFromBlood)
                continue;

            if (bloodColor != null)
                _sprite.LayerSetColor(target, overlayLayerKey, bloodColor.Value);
        }
    }

    private void RemoveOrganLayers(Entity<OrganDamageVisualsComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;
        RemoveLayers(ent, (ent.Owner, sprite));
    }

    private void UpdateOrganOverlay(Entity<OrganDamageVisualsComponent> ent, DamageSpecifier? damage = null, Color? bloodColor = null)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite) || !TryComp<VisualOrganComponent>(ent, out var visual))
            return;

        if (!_sprite.LayerMapTryGet((ent.Owner, sprite), visual.Layer, out _, false)
            && !TryInitLayers((ent.Owner, visual)))
            return;

        UpdateOverlay(ent, (ent.Owner, sprite), damage, bloodColor);
    }
}
