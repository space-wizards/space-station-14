using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.Humanoid;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Client.Body;


///<remarks>
///
/// Nubody Layers
/// =============
///
/// OVERVIEW
///
/// Layers are ordered like a tree. The root ordering is defined in the
/// <see cref="BaseSpeciesLayers"/> prototype and describes every base layer that can appear on a body.
/// These base layers are ordered, and must stay in that order even when not all of
/// them are present.
///
/// Every visible organ has a main base layer, such as the chest layer for the torso organ.
/// Not every base layer has an organ. For example, the tail is
/// not an organ but still has a dedicated layer. These layers exist to order clothing
/// and markings.
///
/// More layers can be added if a species requires them, they should be kept inside their category.
/// They will need to be added to "<see cref="BaseSpeciesLayers"/>", <see cref="HumanoidVisualLayers"/>, and <see cref="HumanoidVisualLayersExtension.Sublayers"/> .
///
/// Sprites exist on both the body entity and each organ entity:
///   - The body always inherits all of <see cref="BaseSpeciesLayers"/>, since it may need to
///     display any layer.
///   - An organ only needs the layers it might actually use.
///
///
/// ORGAN LAYERS
///
/// Each organ should define either one main organ layer or none in YAML. For example,
/// a torso starts with only the chest layer. This layer must match
/// <see cref="VisualOrganComponent.Layer"/>.
///
/// Layers that depend on the main layer are then added with
/// <see cref="HumanoidVisualLayersExtension.Sublayers"/> inside <see cref="VisualOrganVisualizer.TryInitLayers"/>.
/// Dependent layers must always sit below the main layer in the <see cref="BaseSpeciesLayers"/>
/// ordering.
///
///
/// ANCHOR LAYERS
///
/// Many of the layers added to an organ are never textured themselves. On a torso,
/// the chest layer displays the chest sprite, but layers such as tail are unused.
/// They exist purely as anchors, so markings and damage overlays can attach their
/// own layers to them.
///
/// To add a layer:
///   1. Find the index of the parent layer. This might be 0 if it hangs off the
///      main layer, or 2-3 if it hangs off something like the tail layer.
///   2. Increment that index by one.
///   3. Insert the new layer at the new index, which bumps every layer above it up by one.
///   4. If needed - repeat step 2 and 3 for as many layers as the system needs.
///
/// This guarantees that marking and damage layers are drawn directly on top of
/// the organ they belong to.
///
/// Core layers from <see cref="BaseSpeciesLayers"/> must never be removed. Layers added on top
/// of them can be removed and each system should be able to fully cleanup the layers added by them.
///
/// The result of this anchoring is that the layers on a torso may look like this:
///
///     Chest Layer
///     |   |-- Chest marking 1
///     |   |-- Chest marking 2
///     |   |-- Chest Brute damage overlay
///     |   |-- Chest Burn damage overlay
///     |-- UndergarmentBottom Layer
///     |   |-- UndergarmentBottom marking 1
///     |-- UndergarmentTop Layer
///     |-- Overlay Layer
///     |-- Tail Layer
///         |-- Tail marking 1
///
/// Layers and textures are applied to both the body and the organ using the <see cref="VisualOrganVisualizer"/>.<c>ApplyVisuals</c>,
/// Changing which uid it changes the sprite for.
///</remarks>
public sealed partial class VisualBodySystem : SharedVisualBodySystem
{
    /// <summary> Placed for documentation validation reasons. </summary>
    [UsedImplicitly]
    private static readonly EntProtoId BaseSpeciesLayers = "BaseSpeciesLayers";

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private VisualOrganVisualizer _organVisualizer = default!;
    [Dependency] private VisualOrganMarkingsVisualizer _organMarkingsVisualizer = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private EntityQuery<AppearanceComponent> _appearanceQuery = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.AccessibilityClientCensorNudity, OnCensorshipChanged, true);
        Subs.CVar(_cfg, CCVars.AccessibilityServerCensorNudity, OnCensorshipChanged, true);
    }

    private void OnCensorshipChanged(bool value)
    {
        var query = AllEntityQuery<VisualOrganMarkingsComponent>();
        while (query.MoveNext(out var ent, out var _))
        {
            _appearance.SetData(ent, VisualOrganKeys.ForceUpdate, true);
        }
    }

    protected override void OnOrganGotInserted(Entity<VisualOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        base.OnOrganGotInserted(ent, ref args);

        // This is required as when leaving PVS range the organ removal is triggered
        if (_appearanceQuery.TryComp(ent, out var appearance))
            _appearance.QueueUpdate(ent, appearance);
    }

    protected override void OnOrganGotRemoved(Entity<VisualOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        base.OnOrganGotRemoved(ent, ref args);

        _organVisualizer.RemoveVisual(args.Target, ent.Comp.Layer);
        if (_appearanceQuery.TryComp(ent, out var appearance))
            _appearance.QueueUpdate(ent, appearance);
    }

    protected override void OnMarkingsGotInserted(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotInsertedEvent args)
    {
        base.OnMarkingsGotInserted(ent, ref args);

        // This is required as when leaving PVS range the organ removal is triggered
        if (_appearanceQuery.TryComp(ent, out var appearance))
            _appearance.QueueUpdate(ent, appearance);
    }

    protected override void OnMarkingsGotRemoved(Entity<VisualOrganMarkingsComponent> ent, ref OrganGotRemovedEvent args)
    {
        base.OnMarkingsGotRemoved(ent, ref args);

        _organMarkingsVisualizer.RemoveMarkings(ent, args.Target);
        if (_appearanceQuery.TryComp(ent, out var appearance))
            _appearance.QueueUpdate(ent, appearance);
    }
}
