using Robust.Shared.Physics.Systems;

namespace Content.Shared.Foldable;

/// <summary>
/// System used by the <see cref="DynamicFoldableComponent"/>, used for the fixture modification of the foldable entities.
/// </summary>
public sealed partial class DynamicFoldableSystem : EntitySystem
{
    [Dependency] private FixtureSystem _fixtures = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<DynamicFoldableComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp(ent, out FoldableComponent? comp))
            return;

        var fixture = _fixtures.GetFixtureOrNull(ent, ent.Comp.FixtureId);

        if (fixture != null)
            _physics.SetHard(ent, fixture, !comp.IsFolded);
    }

    [SubscribeLocalEvent]
    private void OnFolded(Entity<DynamicFoldableComponent> ent, ref FoldedEvent args)
    {
        var fixture = _fixtures.GetFixtureOrNull(ent, ent.Comp.FixtureId);

        if (fixture != null)
            _physics.SetHard(ent, fixture, !args.IsFolded);
    }
}
