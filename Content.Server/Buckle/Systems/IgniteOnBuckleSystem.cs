using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Buckle.Components;
using Robust.Shared.Timing;

namespace Content.Server.Buckle.Systems;

public sealed partial class IgniteOnBuckleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private FlammableSystem _flammable = default!;

    [SubscribeLocalEvent]
    private void OnStrapped(Entity<IgniteOnBuckleComponent> ent, ref StrappedEvent args)
    {
        // We cache the values here to the other component.
        // This is done so we have to do less lookups
        var comp = EnsureComp<ActiveIgniteOnBuckleComponent>(args.Buckle);
        comp.FireStacks = ent.Comp.FireStacks;
        comp.MaxFireStacks = ent.Comp.MaxFireStacks;
        comp.IgniteTime = ent.Comp.IgniteTime;
    }

    [SubscribeLocalEvent]
    private void OnInit(Entity<IgniteOnBuckleComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<StrapComponent>(ent, out var strap))
            return;

        foreach (var buckled in strap.BuckledEntities)
        {
            var comp = EnsureComp<ActiveIgniteOnBuckleComponent>(buckled);
            comp.FireStacks = ent.Comp.FireStacks;
            comp.MaxFireStacks = ent.Comp.MaxFireStacks;
            comp.IgniteTime = ent.Comp.IgniteTime;
        }
    }

    [SubscribeLocalEvent]
    private void ActiveOnInit(Entity<ActiveIgniteOnBuckleComponent> ent, ref MapInitEvent args)
    {
        // Handle this via a separate MapInit so the component can be added by itself if need be.
        ent.Comp.NextIgniteTime = _timing.CurTime + ent.Comp.NextIgniteTime;
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnUnstrapped(Entity<IgniteOnBuckleComponent> ent, ref UnstrappedEvent args)
    {
        RemCompDeferred<ActiveIgniteOnBuckleComponent>(args.Buckle);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<IgniteOnBuckleComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<StrapComponent>(ent, out var strap))
            return;

        foreach (var buckled in strap.BuckledEntities)
            RemCompDeferred<ActiveIgniteOnBuckleComponent>(buckled);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;

        var query = EntityQueryEnumerator<ActiveIgniteOnBuckleComponent, FlammableComponent>();
        while (query.MoveNext(out var uid, out var igniteComponent, out var flammableComponent))
        {
            if (curTime < igniteComponent.NextIgniteTime)
                continue;

            igniteComponent.NextIgniteTime += TimeSpan.FromSeconds(igniteComponent.IgniteTime);
            Dirty(uid, igniteComponent);

            if (flammableComponent.FireStacks > igniteComponent.MaxFireStacks)
                continue;

            var stacks = flammableComponent.FireStacks + igniteComponent.FireStacks;
            if (igniteComponent.MaxFireStacks.HasValue)
                stacks = Math.Min(stacks, igniteComponent.MaxFireStacks.Value);

            _flammable.SetFireStacks((uid, flammableComponent), stacks, true);
        }
    }
}
