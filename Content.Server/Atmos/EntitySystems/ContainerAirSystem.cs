using System.Diagnostics.CodeAnalysis;
using Content.Server.Atmos.Components;
using Content.Shared.Atmos;
using Robust.Shared.Containers;

namespace Content.Server.Atmos.EntitySystems;

/// <summary>
/// Provides access to container air and exposes airtight mixtures to atmosphere consumers.
/// </summary>
public sealed partial class ContainerAirSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = default!;

    [SubscribeLocalEvent]
    private static void OnComponentInit(Entity<ContainerAirComponent> ent, ref ComponentInit args)
    {
        var volume = ent.Comp.AirVolume;
        if (!float.IsFinite(volume) || volume <= 0f)
        {
            throw new InvalidOperationException($"Container air volume must be finite and greater than zero, but was {volume}.");
        }

        ent.Comp.Air.Volume = volume;
    }

    /// <summary>
    /// Gets an entity's stored mixture without creating or resetting it.
    /// </summary>
    /// <param name="uid">The entity to check.</param>
    /// <param name="air">The mixture, if the entity has one.</param>
    public bool TryGetAir(EntityUid uid, [NotNullWhen(true)] out GasMixture? air)
    {
        if (!TryComp<ContainerAirComponent>(uid, out var component))
        {
            air = null;
            return false;
        }

        air = component.Air;
        return true;
    }

    /// <summary>
    /// Gets an entity's stored air mixture if its air store is airtight.
    /// </summary>
    /// <param name="uid">The entity to check.</param>
    /// <param name="air">The mixture, if the entity has an airtight air store.</param>
    public bool TryGetAirtightAir(EntityUid uid, [NotNullWhen(true)] out GasMixture? air)
    {
        if (!TryComp<ContainerAirComponent>(uid, out var component) || !component.Airtight)
        {
            air = null;
            return false;
        }

        air = component.Air;
        return true;
    }

    /// <summary>
    /// Gets the nearest airtight mixture in an entity's container chain.
    /// </summary>
    /// <param name="uid">The entity whose atmosphere to find.</param>
    /// <param name="air">The nearest airtight mixture, if one is found.</param>
    public bool TryGetAirFor(EntityUid uid, [NotNullWhen(true)] out GasMixture? air)
    {
        foreach (var container in _containers.GetContainingContainers((uid, null)))
        {
            if (!TryComp<ContainerAirComponent>(container.Owner, out var component))
                continue;

            if (!component.Airtight)
                continue;

            air = component.Air;
            return true;
        }

        air = null;
        return false;
    }

    [SubscribeLocalEvent]
    private void OnGetAir(Entity<TransformComponent> ent, ref AtmosExposedGetAirEvent args)
    {
        if (args.Handled || !TryGetAirFor(ent.Owner, out var air))
            return;

        args.Gas = air;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private static void OnGetFilterAir(Entity<ContainerAirComponent> ent, ref GetFilterAirEvent args)
    {
        if (args.Air != null)
            return;

        args.Air = ent.Comp.Air;
    }
}
