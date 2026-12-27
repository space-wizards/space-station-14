using Content.Shared.Anomaly.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Anomaly;

[Serializable, NetSerializable]
public enum AnomalyVisuals : byte
{
    IsPulsing,
    Supercritical
}

[Serializable, NetSerializable]
public enum AnomalyVisualLayers : byte
{
    Base,
    Animated
}

[Serializable, NetSerializable]
public enum AnomalyStabilityVisuals : byte
{
    Stable = 1,
    Decaying = 2,
    Growing = 3,
}

/// <summary>
/// The types of anomalous particles used
/// for interfacing with anomalies.
/// </summary>
/// <remarks>
/// The only thought behind these names is that
/// they're a continuation of radioactive particles.
/// Yes i know detla+ waves exist, but they're not
/// common enough for me to care.
/// </remarks>
[Serializable, NetSerializable]
public enum AnomalousParticleType : byte
{
    Delta,
    Epsilon,
    Zeta,
    Sigma,
    Default
}

[Serializable, NetSerializable]
public enum AnomalyVesselVisuals : byte
{
    HasAnomaly,
    AnomalySeverity,
}

[Serializable, NetSerializable]
public enum AnomalyVesselVisualLayers : byte
{
    Base
}

[Serializable, NetSerializable]
public enum AnomalyGeneratorVisuals : byte
{
    Generating
}

[Serializable, NetSerializable]
public enum AnomalyGeneratorVisualLayers : byte
{
    Base
}

[Serializable, NetSerializable]
public enum AnomalyScannerUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum AnomalyScannerVisuals : byte
{
    HasAnomaly,
    AnomalyStability,
    AnomalySeverity,
    AnomalyNextPulse,
    AnomalyIsSupercritical,
}

[Serializable, NetSerializable]
public enum AnomalyScannerVisualLayers : byte
{
    Base,
    Screen,
    SeverityMask,
    Stability,
    Pulse,
    Supercritical,
}

[Serializable, NetSerializable]
public enum AnomalySecretData : byte
{
    Severity,
    Stability,
    OutputPoint,
    ParticleDanger,
    ParticleUnstable,
    ParticleContainment,
    ParticleTransformation,
    Behavior,
    Default
}

[Serializable, NetSerializable]
public record struct AnomalyScannerData
{
    public float? Severity;
    public AnomalyStabilityVisuals? Stability;
    public int? PointOutput;
    public AnomalousParticleType? SeverityParticle;
    public AnomalousParticleType? DestabilizingParticle;
    public AnomalousParticleType? WeakeningParticle;
    public AnomalousParticleType? TransformationParticle;
    public ProtoId<AnomalyBehaviorPrototype>? Behavior;
    public TimeSpan NextPulseTime;
    public ushort SecretMask;

}

[Serializable, NetSerializable]
public enum AnomalyGeneratorUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public sealed class AnomalyGeneratorUserInterfaceState : BoundUserInterfaceState
{
    public TimeSpan CooldownEndTime;

    public int FuelAmount;

    public int FuelCost;

    public AnomalyGeneratorUserInterfaceState(TimeSpan cooldownEndTime, int fuelAmount, int fuelCost)
    {
        CooldownEndTime = cooldownEndTime;
        FuelAmount = fuelAmount;
        FuelCost = fuelCost;
    }
}

[Serializable, NetSerializable]
public sealed class AnomalyGeneratorGenerateButtonPressedEvent : BoundUserInterfaceMessage
{

}
