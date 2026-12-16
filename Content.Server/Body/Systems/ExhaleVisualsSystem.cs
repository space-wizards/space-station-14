using System.Numerics;
using Content.Server.Body.Components;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Inventory;
using Robust.Server.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Body.Systems;

/// <summary>
/// This handles...
/// </summary>
public sealed partial class ExhaleVisualsSystem : EntitySystem
{
    [Dependency] private InventorySystem _invSys = default!;
    [Dependency] private TransformSystem _xform = default!;

    [SubscribeLocalEvent]
    public void OnExhale(Entity<ExhaleVisualsComponent> ent, ref ExhaledGasEvent args)
    {
        if (args.Gas.Temperature > ent.Comp.MaxTemperature
            || ent.Comp.BlockedSlot is not null
                && _invSys.TryGetSlotContainer(ent, ent.Comp.BlockedSlot, out var blockedSlot, out _)
                && blockedSlot.ContainedEntity is not null)
            return;

        var xform = Transform(ent);
        var entDir = xform.LocalRotation.GetCardinalDir();
        var entOffset = Vector2.Zero;

        foreach (var (dir, offset) in ent.Comp.Offsets)
        {
            if (dir != entDir)
                continue;

            entOffset = offset;
            break;
        }

        var coords = _xform.GetMapCoordinates(ent, xform).Offset(entOffset);

        Spawn(ent.Comp.SpawnId, coords);
    }
}
