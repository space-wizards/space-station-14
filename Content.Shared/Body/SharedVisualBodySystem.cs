using System.Linq;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;

namespace Content.Shared.Body;

/// <summary>
/// Class responsible for managing the appearance of an entity with <see cref="VisualBodyComponent" /> via its organs with <see cref="VisualOrganComponent" />
/// </summary>
public abstract partial class SharedVisualBodySystem : EntitySystem
{
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VisualOrganComponent, BodyRelayedEvent<OrganCopyAppearanceEvent>>(OnVisualOrganCopyAppearance);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, BodyRelayedEvent<OrganCopyAppearanceEvent>>(OnMarkingsOrganCopyAppearance);
        SubscribeLocalEvent<OrganDamageVisualsComponent, BodyRelayedEvent<OrganCopyAppearanceEvent>>(OnOrganDamageCopyAppearance);
        SubscribeLocalEvent<VisualOrganComponent, BodyRelayedEvent<ApplyOrganProfileDataEvent>>(OnVisualOrganApplyProfile);
        SubscribeLocalEvent<VisualOrganMarkingsComponent, BodyRelayedEvent<ApplyOrganMarkingsEvent>>(OnMarkingsOrganApplyMarkings);

        InitializeModifiers();
        InitializeInitial();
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
        Dirty(ent);
    }

    protected virtual void SetOrganAppearance(Entity<VisualOrganComponent> ent, PrototypeLayerData data, ProtoId<DisplacementDataPrototype>? displacement)
    {
        ent.Comp.Data = data;
        ent.Comp.Displacement = displacement;
        Dirty(ent);
    }

    protected virtual void SetOrganMarkings(Entity<VisualOrganMarkingsComponent> ent, Dictionary<HumanoidVisualLayers, List<Marking>> markings, Dictionary<HumanoidVisualLayers, DisplacementData> displacement)
    {
        SetOrganMarkings(ent, markings, displacement, ent.Comp.HideableLayers);
    }

    protected virtual void SetOrganMarkings(Entity<VisualOrganMarkingsComponent> ent, Dictionary<HumanoidVisualLayers, List<Marking>> markings, Dictionary<HumanoidVisualLayers, DisplacementData> displacement, HashSet<Enum> hideability)
    {
        ent.Comp.Markings = markings;
        ent.Comp.MarkingsDisplacement = displacement.ShallowClone();
        ent.Comp.HideableLayers = hideability;
        Dirty(ent);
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

    private void OnOrganDamageCopyAppearance(Entity<OrganDamageVisualsComponent> ent, ref BodyRelayedEvent<OrganCopyAppearanceEvent> args)
    {
        if (!TryComp<OrganDamageVisualsComponent>(args.Args.Organ, out var otherVis)
            || !TryComp<VisualOrganComponent>(args.Args.Organ, out var other)
            || !TryComp<VisualOrganComponent>(ent, out var organ))
            return;

        if (!other.Layer.Equals(organ.Layer))
            return;

        ChangeOrganDamageVisuals(ent, otherVis.DamageGroups, otherVis.MaskPath, otherVis.Displacement);
    }

    protected virtual void ChangeOrganDamageVisuals(Entity<OrganDamageVisualsComponent> ent,
        Dictionary<ProtoId<DamageGroupPrototype>, VisualOrganGroup> damageGroups,
        ResPath maskPath,
        ProtoId<DisplacementDataPrototype>? displacement)
    {
        ent.Comp.DamageGroups = damageGroups.ShallowClone();
        ent.Comp.MaskPath = maskPath;
        ent.Comp.Displacement = displacement;
        Dirty(ent);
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

        if (ent.Comp.Layer.Equals(HumanoidVisualLayers.Eyes))
            SetOrganColor(ent, ent.Comp.Profile.EyeColor);
        else
            SetOrganColor(ent, ent.Comp.Profile.SkinColor);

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

        var profile = Comp<VisualOrganComponent>(ent).Profile;
        var resolved = organMarkings.ToDictionary(
            kvp => kvp.Key,
            kvp => ResolveMarkings(kvp.Value, profile.SkinColor, profile.EyeColor, groupProto.Appearances));

        SetOrganMarkings(ent, resolved, ent.Comp.MarkingsDisplacement);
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

