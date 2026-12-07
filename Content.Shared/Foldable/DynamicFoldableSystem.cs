using Content.Shared.Physics;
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

        ToggleFixture(ent, comp.IsFolded);
    }

    [SubscribeLocalEvent]
    private void OnFolded(Entity<DynamicFoldableComponent> ent, ref FoldedEvent args)
    {
        ToggleFixture(ent, args.IsFolded);
    }

    private void ToggleFixture(Entity<DynamicFoldableComponent> ent, bool folded)
    {
        var fixture = _fixtures.GetFixtureOrNull(ent, ent.Comp.FixtureId);

        if (fixture is null)
            return;
        
        if (folded)
            _physics.SetCollisionMask(ent, ent.Comp.FixtureId, fixture, (int)CollisionGroup.ItemMask);
        else
            _physics.SetCollisionMask(ent, ent.Comp.FixtureId, fixture, (int)CollisionGroup.TableMask);
    }
}
