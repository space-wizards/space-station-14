using Content.Client.Body;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DisplacementMap;
using Content.Shared.Gibbing;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Body;

public sealed partial class VisualBodySystem
{
    private static readonly ProtoId<ShaderPrototype> Shader = "Masked";

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private BloodstreamSystem _bloodstreamSystem = default!;

    [SubscribeLocalEvent]
    private void OnOrganState(Entity<OrganDamageVisualsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body)
            || !TryComp<DamageableComponent>(ent, out var damageableComponent))
            return;

        var damage = _damageable.GetAllDamage((ent.Owner, damageableComponent));

        UpdateOrganOverlay(ent, damage);

        UpdateOverlay(ent, body, damage);
    }

    protected override void ChangeOrganDamageVisuals(Entity<OrganDamageVisualsComponent> ent,
        Dictionary<ProtoId<DamageGroupPrototype>, VisualOrganGroup> damageGroups,
        ResPath maskPath,
        DisplacementData? displacement)
    {
        var oldDisplacement = ent.Comp.Displacement;
        base.ChangeOrganDamageVisuals(ent, damageGroups, maskPath, displacement);

        if (oldDisplacement != displacement)
        {
            if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body))
                return;

            RemoveLayers(ent, body);

            SetupLayers(ent, body);
        }
    }


    [SubscribeLocalEvent]
    private void OnDamageChange(Entity<DamageVisualsOnOrgansComponent> ent, ref DamageChangedEvent args)
    {
        if (!TryComp<BodyComponent>(ent, out var bodyComponent)
            || !TryComp<DamageableComponent>(ent, out var damageableComponent))
            return;

        var damage = _damageable.GetAllDamage((ent.Owner, damageableComponent));

        foreach (var organ in bodyComponent.Organs?.ContainedEntities ?? [])
        {
            if (!TryComp<OrganDamageVisualsComponent>(organ, out var organDamageVisualsComponent))
                continue;

            UpdateOrganOverlay((organ, organDamageVisualsComponent), damage);

            UpdateOverlay((organ, organDamageVisualsComponent), ent.Owner, damage);
        }
    }

    [SubscribeLocalEvent]
    private void OnOrganGotInserted(Entity<OrganDamageVisualsComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body))
            return;

        SetupLayers(ent, args.Target);
        UpdateOverlay(ent, args.Target);

        UpdateOrganOverlay(ent);
    }

    [SubscribeLocalEvent]
    private void OnOrganGotRemoved(Entity<OrganDamageVisualsComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (ent.Comp.RemoveOverlayOnDropped)
        {
            RemoveOrganLayers(ent);
            return;
        }
        SetupLayers(ent, ent.Owner);

        DamageSpecifier? damage = null;

        if (TryComp<DamageableComponent>(args.Target, out var damageableComponent))
            damage = _damageable.GetAllDamage((args.Target, damageableComponent));

        Color? color = null;

        if (TryComp<BloodstreamComponent>(args.Target, out var bloodstreamComponent) && _bloodstreamSystem.TryGetInitialBloodColor((args.Target, bloodstreamComponent), out var initialColor))
            color = initialColor;

        UpdateOrganOverlay(ent, damage, color);

        if (Comp<OrganComponent>(ent).Body is not { } body
            || !HasComp<DamageVisualsOnOrgansComponent>(body))
            return;

        RemoveLayers(ent, args.Target);
    }

    [SubscribeLocalEvent]
    private void OnBeingGibbed(Entity<OrganDamageVisualsComponent> ent, ref BodyRelayedEvent<GibbedBeforeDeletionEvent> args)
    {
        if (ent.Comp.RemoveOverlayOnDropped)
        {
            RemoveOrganLayers(ent);
            return;
        }
        SetupLayers(ent, ent.Owner);

        DamageSpecifier? damage = null;

        if (TryComp<DamageableComponent>(ent, out var damageableComponent))
            damage = _damageable.GetAllDamage((args.Body.Owner, damageableComponent));

        Color? color = null;

        if (TryComp<BloodstreamComponent>(args.Body.Owner, out var bloodstreamComponent) && _bloodstreamSystem.TryGetInitialBloodColor((args.Body.Owner, bloodstreamComponent), out var initialColor))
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

            var maskLayerIdx = _sprite.AddLayer(target, new SpriteSpecifier.Rsi(ent.Comp.MaskPath, organLayer.ToString()));
            _sprite.LayerMapSet(target, maskLayerKey, maskLayerIdx);
            var ok = _sprite.TryGetLayer(target, maskLayerIdx, out var maskLayer, true);

            if (ent.Comp.Displacement != null)
            {
                _displacement.TryAddDisplacement(
                    ent.Comp.Displacement,
                    targetSprite,
                    layerIndex,
                    overlayLayerKey,
                    out _
                );

                _displacement.TryAddDisplacement(
                    ent.Comp.Displacement,
                    targetSprite,
                    maskLayerIdx,
                    maskLayerKey,
                    out _
                );
            }
            else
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

        foreach (var (group, data) in ent.Comp.DamageGroups)
        {
            var maskLayerKey = $"{visualOrgan.Layer}-{group}-mask";
            var overlayLayerKey = $"{visualOrgan.Layer}-{group}-layer";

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

            Color? color = bloodColor;

            if (color == null && TryComp<BloodstreamComponent>(target.Owner, out var bloodstreamComponent))
            {
                if (!_bloodstreamSystem.TryGetInitialBloodColor((target.Owner, bloodstreamComponent), out var initialColor))
                    continue;

                color = initialColor;
            }

            if (color is not { } finalColor)
                continue;

            _sprite.LayerSetColor(target, overlayLayerKey, finalColor);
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
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        UpdateOverlay(ent, (ent.Owner, sprite), damage, bloodColor);
    }
}
