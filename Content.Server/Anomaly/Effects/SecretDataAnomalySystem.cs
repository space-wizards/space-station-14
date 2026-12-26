using Content.Server.Anomaly.Components;
using Robust.Shared.Random;

namespace Content.Server.Anomaly.Effects;

public sealed partial class SecretDataAnomalySystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;

    private readonly List<AnomalySecretData> _data = new();

    /// <summary> Randomizes secret data for anomaly if <see cref="SecretDataAnomalyComponent.RandomStartSecret"/> is set. </summary>
    [SubscribeLocalEvent]
    private void OnMapInit(Entity<SecretDataAnomalyComponent> ent, ref MapInitEvent args)
    {
        var component = ent.Comp;
        if (!component.RandomStartSecret.HasValue)
            return;

        var secretsCount  = component.RandomStartSecret.Value.Next(_random);
        RandomizeSecret(ent, secretsCount, component);
    }

    /// <summary>
    /// Randomizes secret data for anomaly.
    /// </summary>
    /// <param name="uid"> Anomaly entity. </param>
    /// <param name="count"> Count of data fields that should be made secret. </param>
    /// <param name="component"> Secret component (will attempt to resolve if not provided). </param>
    public void RandomizeSecret(EntityUid uid, int count, SecretDataAnomalyComponent? component = null)
    {
        if (!Resolve(uid, ref component))
            return;

        component.Secret.Clear();

        // I also considered just adding all the enum values and pruning but that seems more wasteful.
        _data.Clear();
        _data.AddRange(Enum.GetValues<AnomalySecretData>());
        var actualCount = Math.Min(count, _data.Count);

        for (int i = 0; i < actualCount; i++)
        {
            var picked = _random.PickAndTake(_data);
            component.Secret.Add(picked);
        }
    }

    /// <summary>
    /// Checks if provided anomaly data field should be hidden data.
    /// </summary>
    /// <param name="uid"> Anomaly entity. </param>
    /// <param name="item"> Anomaly data field, that can be secret. </param>
    /// <param name="component"> Secret component (will attempt to resolve if not provided). </param>
    /// <returns> True if field is secret, false otherwise. </returns>
    public bool IsSecret(EntityUid uid, AnomalySecretData item, SecretDataAnomalyComponent? component = null)
    {
        if (!Resolve(uid, ref component, logMissing: false))
            return false;

        return component.Secret.Contains(item);
    }
}
