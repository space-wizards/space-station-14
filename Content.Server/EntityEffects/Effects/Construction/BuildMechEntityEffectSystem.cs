using Content.Server.Construction;
using Content.Server.Mech.Systems;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects.Construction;
using JetBrains.Annotations;
using Robust.Server.Containers;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.EntityEffects.Effects.Construction;

/// <summary>
/// Creates the mech entity while transferring all relevant parts inside of it,
/// for right now, the cell that was used in construction.
/// </summary>
[UsedImplicitly, DataDefinition]
public sealed partial class BuildMechEntityEffectSystem : EntityEffectSystem<TransformComponent, BuildMech>
{
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private ServerMechSystem _mech = default!;

    [DataField(required: true)]
    public EntProtoId MechPrototype;

    [DataField]
    public string Container = "battery-container";

    protected override void Effect(Entity<TransformComponent> ent, ref EntityEffectEvent<BuildMech> args)
    {
        var sawmill = Logger.GetSawmill("construction.mech");

        if (!TryComp(ent.Owner, out ContainerManagerComponent? containerManager))
        {
            sawmill.Warning($"Mech construct entity {ent.Owner} did not have a container manager! Aborting build mech action.");
            return;
        }

        if (!_container.TryGetContainer(ent.Owner, Container, out var container, containerManager))
        {
            sawmill.Warning($"Mech construct entity {ent.Owner} did not have the specified '{Container}' container! Aborting build mech action.");
            return;
        }

        if (container.ContainedEntities.Count != 1)
        {
            sawmill.Warning($"Mech construct entity {ent.Owner} did not have exactly one item in the specified '{Container}' container! Aborting build mech action.");
            return;
        }

        var cell = container.ContainedEntities[0];

        if (!_container.Remove(cell, container))
        {
            sawmill.Warning($"Mech construct entity {ent.Owner} could not remove its power cell from container \"{Container}\". Aborting build mech action.");
            return;
        }

        var transform = Transform(ent.Owner);
        var mech = SpawnAtPosition(MechPrototype, transform.Coordinates);

        if (!_mech.InsertBattery(mech, cell))
        {
            sawmill.Warning($"Mech construct entity {ent.Owner} could not transfer its power cell to the new mech.");
            QueueDel(mech);

            if (!_container.Insert(cell, container))
                sawmill.Error($"Mech construct entity {ent.Owner} could not return its power cell to container \"{Container}\".");

            return;
        }

        var entChangeEv = new ConstructionChangeEntityEvent(mech, ent.Owner);
        RaiseLocalEvent(ent.Owner, entChangeEv);
        RaiseLocalEvent(mech, entChangeEv, broadcast: true);
        QueueDel(ent.Owner);
    }
}
