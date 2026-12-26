using Content.Shared.DeviceLinking.Events;
using Content.Shared.DeviceLinking.Payloads;
using Content.Shared.Power.Generator;

namespace Content.Server.Power.Generator;

public sealed partial class GeneratorSignalControlSystem: EntitySystem
{
    [Dependency] private GeneratorSystem _generator = default!;
    [Dependency] private ActiveGeneratorRevvingSystem _revving = default!;

    /// <summary>
    /// Change the state of the generator depending on what signal is sent.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnSignalReceived(Entity<GeneratorSignalControlComponent> ent, ref SignalReceivedEvent args)
    {
        if (!TryComp<FuelGeneratorComponent>(ent.Owner, out var generator))
            return;

        if (args.Port == ent.Comp.OnPort)
        {
            _revving.StartAutoRevving(ent.Owner);
        }
        else if (args.Port == ent.Comp.OffPort)
        {
            _generator.SetFuelGeneratorOn(ent.Owner, false, generator);
            _revving.StopAutoRevving(ent.Owner);
        }
        else if (args.Port == ent.Comp.TogglePort)
        {
            if (generator.On)
            {
                _generator.SetFuelGeneratorOn(ent.Owner, false, generator);
                _revving.StopAutoRevving(ent.Owner);
            }
            else
            {
                _revving.StartAutoRevving(ent.Owner);
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnSignalReceived(Entity<GeneratorSignalControlComponent> ent, ref SignalReceivedEvent<LogicStatePayload> args)
    {
        SignalReceivedEvent ev = args;
        OnSignalReceived(ent, ref ev);
    }
}
