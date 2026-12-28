using Content.Shared.Body;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Client.Body;

public sealed partial class VisualBodySystem : SharedVisualBodySystem
{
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
