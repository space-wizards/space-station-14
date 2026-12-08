using Content.Shared.Medical.SuitSensors;
using Content.Shared.Pinpointer;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Trigger.Components.Effects;
using Robust.Shared.Utility;

namespace Content.Shared.Trigger.Systems;

public sealed partial class EmergencyBeaconOnTriggerSystem : XOnTriggerSystem<EmergencyBeaconOnTriggerComponent>
{
    [Dependency] private SharedRadioSystem _radio = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedSuitSensorSystem _sensor = default!;

    [Dependency] private EntityQuery<SuitSensorComponent> _sensorQuery;

    protected override void OnTrigger(Entity<EmergencyBeaconOnTriggerComponent> ent, EntityUid _, ref TriggerEvent args)
    {
        args.Handled = true;

        var sensor = _sensorQuery.Comp(ent.Owner);
        sensor.Active = true;
        _sensor.SetSensor((ent.Owner, sensor), SuitSensorMode.SensorCordsOnly);

        // Send the radio messages
        var posText = FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString(ent.Owner));
        var message = $"An emergency beacon has been activated {posText}!";
        foreach (var channel in new List<string> {"Security", "Medical"})
        {
            _radio.SendRadioMessage(ent.Owner, message, channel, ent.Owner);
        }
    }
}
