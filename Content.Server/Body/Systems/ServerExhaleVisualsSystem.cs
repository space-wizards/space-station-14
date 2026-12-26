using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Systems;
using Robust.Shared.Player;

namespace Content.Server.Body.Systems;

/// <inheritdoc/>
/// <remarks>
/// Server side only handles events and raises networked events
/// </remarks>
public sealed partial class ServerExhaleVisualsSystem : ExhaleVisualsSystem
{
    [Dependency] private EntityQuery<InternalsComponent> _internalsQuery;

    [SubscribeLocalEvent]
    public void OnExhale(Entity<ExhaleVisualsComponent> ent, ref SuccessfullyExhaledGasEvent args)
    {
        // Don't create visual when entity uses internals, because... This is kinda logical?
        // Of course entity always exhales into the environment, but there is anyway should exist something that will prevent entity from creating exhale visuals when entity uses hardsuit/gasmask.
        if (args.Gas.Temperature > ent.Comp.MaxTemperature
            || _internalsQuery.TryComp(ent, out var internalsComponent) && internalsComponent.GasTankEntity is not null)
            return;

        var filter = Filter.Pvs(ent);
        var ev = new ExhaleParticleEvent(GetNetEntity(ent));
        RaiseNetworkEvent(ev, filter);
    }
}
