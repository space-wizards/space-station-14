using Content.Shared.Rockhill;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;

namespace Content.Client.Rockhill;

/// <summary>Select the sprite in the same container operation that exposes it to the world.</summary>
public sealed class RockhillBackpackSpriteSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprites = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, EntGotInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<RockhillBackpackVisualsComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnStartup(EntityUid uid, RockhillBackpackVisualsComponent component, ComponentStartup args) =>
        SetContained(uid, _containers.IsEntityInContainer(uid));

    private void OnInserted(EntityUid uid, RockhillBackpackVisualsComponent component, EntGotInsertedIntoContainerMessage args) =>
        SetContained(uid, true);

    private void OnRemoved(EntityUid uid, RockhillBackpackVisualsComponent component, EntGotRemovedFromContainerMessage args) =>
        SetContained(uid, false);

    private void SetContained(EntityUid uid, bool contained)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite))
            _sprites.LayerSetRsiState((uid, sprite), RockhillBackpackVisuals.Bag, contained ? "icon" : "ground");
    }
}
