using System.Numerics;
using Content.Server.Body.Components;
using Content.Shared.Body.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Inventory;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server.Body.Systems;

/// <summary>
/// This handles...
/// </summary>
public sealed partial class ServerExhaleVisualsSystem : EntitySystem
{
    [Dependency] private InventorySystem _invSys = default!;
    [Dependency] private TransformSystem _xform = default!;
    [Dependency] private InternalsSystem _internals = default!;

    [Dependency] private EntityQuery<InternalsComponent> _internalsQuery;

    [SubscribeLocalEvent]
    public void OnExhale(Entity<ExhaleVisualsComponent> ent, ref SuccessfullyExhaledGasEvent args)
    {
        // Don't create visual when entity uses internals, because... This is kinda logical?
        // Of course entity always exhales into the environment, but there is anyway should exist something that will prevent entity from creating exhale visuals when entity uses hardsuit/gasmask.
        if (args.Gas.Temperature > ent.Comp.MaxTemperature
            || _internalsQuery.TryComp(ent, out var internalsComponent) && internalsComponent.GasTankEntity is not null)
            return;

        var xform = Transform(ent);
        var entDir = xform.LocalRotation.GetCardinalDir();
        var entOffset = Vector2.Zero;
        var entDrawDepth = 0;

        foreach (var (dir, data) in ent.Comp.Offsets)
        {
            if (dir != entDir)
                continue;

            entOffset = data.Offset;
            entDrawDepth = data.DrawDepth;
            break;
        }

        var coords = _xform.GetMapCoordinates(ent, xform);

        var spawned = Spawn(ent.Comp.SpawnId, coords);
        var particleComp = EnsureComp<BreathParticleComponent>(spawned);
        particleComp.Offset = entOffset;
        particleComp.DrawDepth = entDrawDepth;
        Dirty(spawned, particleComp);

        var filter = Filter.Pvs(ent);
        var ev = new SendEv();
        RaiseNetworkEvent(ev, filter);
    }
}
