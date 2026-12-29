using System.Linq;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Body;

/// <summary>
/// Class responsible for managing the appearance of an entity with <see cref="VisualBodyComponent" /> via its organs with <see cref="VisualOrganComponent" />
/// </summary>
public abstract partial class SharedVisualBodySystem : EntitySystem
{
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    [Dependency] private EntityQuery<AppearanceComponent> _appearanceQuery;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VisualOrganComponent, BodyRelayedEvent<OrganCopyAppearanceEvent>>(OnVisualOrganCopyAppearance);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, BodyRelayedEvent<OrganCopyAppearanceEvent>>(OnMarkingsOrganCopyAppearance);
        SubscribeLocalEvent<VisualOrganComponent, BodyRelayedEvent<ApplyOrganProfileDataEvent>>(OnVisualOrganApplyProfile);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, BodyRelayedEvent<ApplyOrganMarkingsEvent>>(OnMarkingsOrganApplyMarkings);

        InitializeModifiers();
        InitializeInitial();
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<VisualOrganComponent> ent, ref ComponentStartup args)
    {
        if (!_appearanceQuery.TryComp(ent, out var appearance))
            return;

        if (ent.Comp.Layer is HumanoidVisualLayers layer)
            _appearance.SetData(ent, VisualOrganKeys.Layer, layer, appearance);

        if (ent.Comp.Displacement != null)
            _appearance.SetData(ent, VisualOrganKeys.Displacement, ent.Comp.Displacement.Value.Id, appearance);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.Displacement, appearance);

        if (ent.Comp.ItemState is PrototypeLayerData itemState && Comp<OrganComponent>(ent).Body is not { })
            _appearance.SetData(ent, VisualOrganKeys.Sprite, itemState, appearance);
        else
            _appearance.SetData(ent, VisualOrganKeys.Sprite, ent.Comp.Data, appearance);
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<VisualOrganMarkingsComponent> ent, ref ComponentStartup args)
    {
        if (!_appearanceQuery.TryComp(ent, out var appearance))
            return;

        SendMarkingsToAppearance(ent);

        if (ent.Comp.MarkingsDisplacement.Count > 0)
            _appearance.SetData(ent, VisualOrganKeys.MarkingsDisplacement, ent.Comp.MarkingsDisplacement, appearance);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.MarkingsDisplacement, appearance);
    }

    private List<Marking> ResolveMarkings(List<Marking> markings, Color? skinColor, Color? eyeColor, Dictionary<Enum, MarkingsAppearance> appearances)
    {
        var resolved = new List<Marking>();
        var forcedColors = new List<(Marking, MarkingPrototype)>();
        var forcedLayers = new List<(Marking, MarkingPrototype)>();

        // This method uses two loops since some marking with constrained colors care about the colors of previous markings.
        // As such we want to ensure we can apply the markings they rely on first.
        foreach (var marking in markings)
        {
            if (!_marking.TryGetMarking(marking, out var proto))
                continue;

            if (proto.ForcedColoring || appearances.GetValueOrDefault(proto.BodyPart)?.MatchSkin == true)
                forcedColors.Add((marking, proto));
            else if (proto.HasForcedColorLayer())
                forcedLayers.Add((marking, proto));
            else
                resolved.Add(marking);
        }

        foreach (var (marking, prototype) in forcedColors)
        {
            var colors = MarkingColoring.GetMarkingLayerColors(
                prototype,
                skinColor,
                eyeColor,
                resolved);

            var markingWithColor = new Marking(marking.MarkingId, colors)
            {
                Forced = marking.Forced,
            };

            if (appearances.GetValueOrDefault(prototype.BodyPart) is { MatchSkin: true } appearance && skinColor is { } color)
            {
                markingWithColor = markingWithColor.WithColor(color.WithAlpha(appearance.LayerAlpha));
            }

            resolved.Add(markingWithColor);
        }

        // Correct markings with forced per-layer coloring.
        foreach (var (marking, prototype) in forcedLayers)
        {
            var colors = MarkingColoring.GetMarkingLayerColors(
                prototype,
                skinColor,
                eyeColor,
                resolved);

            var newColors = new List<Color>(marking.MarkingColors);
            DebugTools.Assert(prototype.GetColorCount() == prototype.Sprites.Count);
            for (var i = 0; i < prototype.GetColorCount(); i++)
            {
                var layer = prototype.Sprites[i];
                if (layer.ForcedColoring)
                    newColors[i] = colors[i];
            }

            var markingWithColors = new Marking(marking.MarkingId, newColors);
            resolved.Add(markingWithColors);
        }

        return resolved;
    }

    protected virtual void SetOrganColor(Entity<VisualOrganComponent> ent, Color color)
    {
        ent.Comp.Data.Color = color;
        if (ent.Comp.ItemState is PrototypeLayerData itemState && Comp<OrganComponent>(ent).Body is not { })
            _appearance.SetData(ent, VisualOrganKeys.Sprite, itemState);
        else
            _appearance.SetData(ent, VisualOrganKeys.Sprite, ent.Comp.Data);
        Dirty(ent);
    }

    protected virtual void SetOrganAppearance(Entity<VisualOrganComponent> ent, PrototypeLayerData data, ProtoId<DisplacementDataPrototype>? displacement)
    {
        ent.Comp.Data = data;
        ent.Comp.Displacement = displacement;
        Dirty(ent);

        if (!_appearanceQuery.TryComp(ent, out var appearance))
            return;

        if (ent.Comp.ItemState is PrototypeLayerData itemState && Comp<OrganComponent>(ent).Body is not { })
            _appearance.SetData(ent, VisualOrganKeys.Sprite, itemState, appearance);
        else
            _appearance.SetData(ent, VisualOrganKeys.Sprite, data, appearance);
        if (displacement != null)
            _appearance.SetData(ent, VisualOrganKeys.Displacement, displacement.Value.Id, appearance);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.Displacement, appearance);
    }

    protected virtual void SetOrganMarkings(Entity<VisualOrganMarkingsComponent> ent, Dictionary<HumanoidVisualLayers, List<Marking>> markings, Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>> displacement)
    {
        SetOrganMarkings(ent, markings, displacement, ent.Comp.HideableLayers);
    }

    protected virtual void SetOrganMarkings(Entity<VisualOrganMarkingsComponent> ent, Dictionary<HumanoidVisualLayers, List<Marking>> markings, Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>> displacement, HashSet<HumanoidVisualLayers> hideability)
    {
        ent.Comp.Markings = markings;
        ent.Comp.MarkingsDisplacement = displacement.ShallowClone();
        ent.Comp.HideableLayers = hideability;
        Dirty(ent);
        if (!_appearanceQuery.TryComp(ent, out var appearance))
            return;

        SendMarkingsToAppearance(ent);

        if (displacement.Count > 0)
            _appearance.SetData(ent, VisualOrganKeys.MarkingsDisplacement, displacement, appearance);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.MarkingsDisplacement, appearance);
    }

    private void OnVisualOrganCopyAppearance(Entity<VisualOrganComponent> ent, ref BodyRelayedEvent<OrganCopyAppearanceEvent> args)
    {
        if (!TryComp<VisualOrganComponent>(args.Args.Organ, out var other))
            return;

        if (!other.Layer.Equals(ent.Comp.Layer))
            return;

        SetOrganAppearance(ent, other.Data, other.Displacement);
    }

    private void OnMarkingsOrganCopyAppearance(Entity<VisualOrganMarkingsComponent> ent, ref BodyRelayedEvent<OrganCopyAppearanceEvent> args)
    {
        if (!TryComp<VisualOrganMarkingsComponent>(args.Args.Organ, out var other))
            return;

        if (!other.MarkingData.Layers.SetEquals(ent.Comp.MarkingData.Layers))
            return;

        SetOrganMarkings(ent, other.Markings, other.MarkingsDisplacement, other.HideableLayers);
    }

    private void OnVisualOrganApplyProfile(Entity<VisualOrganComponent> ent, ref BodyRelayedEvent<ApplyOrganProfileDataEvent> args)
    {
        if (Comp<OrganComponent>(ent).Category is not { } category)
            return;

        var relevantData = args.Args.Base;
        if (args.Args.Profiles?.TryGetValue(category, out var profile) == true)
            relevantData = profile;

        if (relevantData is not { } data)
            return;

        ent.Comp.Profile = data;

        var profileSkinColor = ent.Comp.Layer.Equals(HumanoidVisualLayers.Eyes)
            ? ent.Comp.Profile.EyeColor
            : ent.Comp.Profile.SkinColor;
        SetOrganColor(ent, profileSkinColor);

        if (ent.Comp.SexStateOverrides is { } overrides && overrides.TryGetValue(data.Sex, out var state))
        {
            ent.Comp.Data.State = state;
            SetOrganAppearance(ent, ent.Comp.Data, ent.Comp.Displacement);
        }
    }

    private void OnMarkingsOrganApplyMarkings(Entity<VisualOrganMarkingsComponent> ent, ref BodyRelayedEvent<ApplyOrganMarkingsEvent> args)
    {
        if (Comp<OrganComponent>(ent).Category is not { } category)
            return;

        if (!args.Args.Markings.TryGetValue(category, out var markingSet))
            return;

        var groupProto = ProtoMan.Index(ent.Comp.MarkingData.Group);
        var organMarkings = ent.Comp.Markings.ShallowClone();
        List<Marking> censorMarkings = new();

        foreach (var layer in ent.Comp.MarkingData.Layers)
        {
            if (!markingSet.TryGetValue(layer, out var markings))
                continue;

            var okSet = new List<Marking>();

            foreach (var marking in markings)
            {
                if (!_marking.TryGetMarking(marking, out _))
                    continue;

                okSet.Add(marking);
            }

            organMarkings[layer] = okSet;
        }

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
                censorMarkings.Add(new(marking, 1));
            }
        }

        if (censorMarkings.Count > 0)
            _appearance.SetData(ent, VisualOrganKeys.CensorMarkings, censorMarkings);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.CensorMarkings);


        var profile = Comp<VisualOrganComponent>(ent).Profile;
        var resolved = organMarkings.ToDictionary(
            kvp => kvp.Key,
            kvp => ResolveMarkings(kvp.Value, profile.SkinColor, profile.EyeColor, groupProto.Appearances));

        SetOrganMarkings(ent, resolved, ent.Comp.MarkingsDisplacement);
    }

    [SubscribeLocalEvent]
    protected virtual void OnOrganGotInserted(Entity<VisualOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        _appearance.SetData(ent, VisualOrganKeys.Body, GetNetEntity(args.Target));
        _appearance.SetData(ent, VisualOrganKeys.Sprite, ent.Comp.Data);
    }

    [SubscribeLocalEvent]
    protected virtual void OnOrganGotRemoved(Entity<VisualOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        _appearance.RemoveData(ent, VisualOrganKeys.Body);
        if (ent.Comp.ItemState is PrototypeLayerData itemState)
            _appearance.SetData(ent, VisualOrganKeys.Sprite, itemState);
    }

    [SubscribeLocalEvent]
    protected virtual void OnMarkingsGotInserted(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotInsertedEvent args)
    {
        _appearance.SetData(ent, VisualOrganKeys.Body, GetNetEntity(args.Target));
    }

    [SubscribeLocalEvent]
    protected virtual void OnMarkingsGotRemoved(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotRemovedEvent args)
    {
        _appearance.RemoveData(ent, VisualOrganKeys.Body);
    }

    [SubscribeLocalEvent]
    private void OnMarkingsChangedVisibility(Entity<VisualOrganMarkingsComponent> ent, ref BodyRelayedEvent<HumanoidLayerVisibilityChangedEvent> args)
    {
        if (!ent.Comp.HideableLayers.Contains(args.Args.Layer))
            return;

        // This hurts.
        args.Args = args.Args with { ShouldHide = true };

        var hiddenLayers = ent.Comp.HiddenLayers;

        foreach (var markings in ent.Comp.Markings.Values)
        {
            foreach (var marking in markings)
            {
                if (!_marking.TryGetMarking(marking, out var proto))
                    continue;

                if (proto.BodyPart != args.Args.Layer)
                    continue;

                var visible = args.Args.Visible;
                if (visible)
                    hiddenLayers.Remove(proto.BodyPart);
                else
                    hiddenLayers.Add(proto.BodyPart);
            }
        }

        SendMarkingsToAppearance(ent);
    }

    private void SendMarkingsToAppearance(Entity<VisualOrganMarkingsComponent> ent)
    {
        var hiddenLayers = new HashSet<HumanoidVisualLayers>(ent.Comp.HiddenLayers);
        var sublayers = hiddenLayers.SelectMany(HumanoidVisualLayersExtension.Sublayers)
            .ToArray();
        hiddenLayers.UnionWith(sublayers);

        var markingsToSend = ent.Comp.Markings
                                .Where(kvp => !hiddenLayers.Contains(kvp.Key))
                                .SelectMany(kvp => kvp.Value)
                                .ToList();
        if (markingsToSend.Count > 0)
            _appearance.SetData(ent, VisualOrganKeys.Markings, markingsToSend);
        else
            _appearance.RemoveData(ent, VisualOrganKeys.Markings);
    }
}

/// <summary>
/// Raised on body entity, when an organ is having its appearance copied to it
/// </summary>
[ByRefEvent]
public readonly record struct OrganCopyAppearanceEvent(EntityUid Organ);

/// <summary>
/// Raised on body entity when profiles are being applied to it
/// </summary>
[ByRefEvent]
public readonly record struct ApplyOrganProfileDataEvent(OrganProfileData? Base, Dictionary<ProtoId<OrganCategoryPrototype>, OrganProfileData>? Profiles);

/// <summary>
/// Raised on body entity when a profile is being applied to it
/// </summary>
[ByRefEvent]
public readonly record struct ApplyOrganMarkingsEvent(Dictionary<ProtoId<OrganCategoryPrototype>, Dictionary<HumanoidVisualLayers, List<Marking>>> Markings);
