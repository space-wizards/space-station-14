using Content.Shared.Rockhill;
using Robust.Shared.Containers;

namespace Content.Server.Rockhill;

public sealed class RockhillBackpackVisualsSystem : EntitySystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, EntGotInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnMapInit(Entity<RockhillBackpackVisualsComponent> ent, ref MapInitEvent args)
    {
        _appearance.SetData(ent.Owner, RockhillBackpackVisuals.InContainer, _containers.IsEntityInContainer(ent.Owner));
    }

    private void OnInserted(EntityUid uid, RockhillBackpackVisualsComponent component, EntGotInsertedIntoContainerMessage args)
    {
        _appearance.SetData(uid, RockhillBackpackVisuals.InContainer, true);
    }

    private void OnRemoved(EntityUid uid, RockhillBackpackVisualsComponent component, EntGotRemovedFromContainerMessage args)
    {
        _appearance.SetData(uid, RockhillBackpackVisuals.InContainer, false);
    }
}
