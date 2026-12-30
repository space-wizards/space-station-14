using Content.Server.Anomaly.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Audio;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Materials;
using Content.Server.Radiation.Systems;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.Anomaly.Prototypes;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Content.Shared.Station.Systems;
using JetBrains.Annotations;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Anomaly;

/// <summary>
/// This handles logic and interactions relating to <see cref="AnomalyComponent"/>
/// </summary>
public sealed partial class ServerAnomalySystem : AnomalySystem
{
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private AmbientSoundSystem _ambient = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private MaterialStorageSystem _material = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private RadiationSystem _radiation = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public const float MinParticleVariation = 0.8f;
    public const float MaxParticleVariation = 1.2f;

    private static readonly ProtoId<WeightedRandomPrototype> WeightListProto = "AnomalyBehaviorList";

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<AnomalyComponent> anomaly, ref MapInitEvent args)
    {
        anomaly.Comp.NextPulseTime = Timing.CurTime + GetPulseLength(anomaly.Comp) * 3; // longer the first time
        ChangeAnomalyStability(anomaly, Random.NextFloat(anomaly.Comp.InitialStabilityRange.Item1 , anomaly.Comp.InitialStabilityRange.Item2), anomaly.Comp);
        ChangeAnomalySeverity(anomaly, Random.NextFloat(anomaly.Comp.InitialSeverityRange.Item1, anomaly.Comp.InitialSeverityRange.Item2), anomaly.Comp);

        ShuffleParticlesEffect(anomaly);
        anomaly.Comp.Continuity = _random.NextFloat(anomaly.Comp.MinContinuity, anomaly.Comp.MaxContinuity);
        anomaly.Comp.InitialContinuity = anomaly.Comp.Continuity;
        SetBehavior(anomaly, GetRandomBehavior());
    }

    public void ShuffleParticlesEffect(Entity<AnomalyComponent> anomaly)
    {
        var particles = new List<AnomalousParticleType>
            { AnomalousParticleType.Delta, AnomalousParticleType.Epsilon, AnomalousParticleType.Zeta, AnomalousParticleType.Sigma };

        anomaly.Comp.SeverityParticleType = Random.PickAndTake(particles);
        anomaly.Comp.DestabilizingParticleType = Random.PickAndTake(particles);
        anomaly.Comp.WeakeningParticleType = Random.PickAndTake(particles);
        anomaly.Comp.TransformationParticleType = Random.PickAndTake(particles);
        Dirty(anomaly);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<AnomalyComponent> anomaly, ref ComponentShutdown args)
    {
        if (anomaly.Comp.CurrentBehavior is not null)
            RemoveBehavior(anomaly, anomaly.Comp.CurrentBehavior.Value);

        EndAnomaly(anomaly, spawnCore: false);
    }

    [SubscribeLocalEvent]
    private void OnStartCollide(Entity<AnomalyComponent> anomaly, ref StartCollideEvent args)
    {
        if (!TryComp<AnomalousParticleComponent>(args.OtherEntity, out var particle))
            return;

        if (args.OtherFixtureId != particle.FixtureId)
            return;

        var attempt = new BeforeAnomalyParticleAffectEvent(anomaly, args.OtherEntity, particle.ParticleType);
        RaiseLocalEvent(anomaly, ref attempt);
        if (attempt.Cancelled)
            return;

        var behaviorMod = 1f;
        if (anomaly.Comp.CurrentBehavior != null)
        {
            var b = ProtoMan.Index(anomaly.Comp.CurrentBehavior.Value);
            behaviorMod = b.ParticleSensivity;
        }
        // small function to randomize because it's easier to read like this
        float VaryValue(float v) => v * behaviorMod * Random.NextFloat(MinParticleVariation, MaxParticleVariation);

        if (IsDestabilizationParticle(anomaly, particle))
        {
            ChangeAnomalyStability(anomaly, VaryValue(particle.StabilityPerDestabilizingHit), anomaly.Comp);
        }
        if (IsSeverityParticle(anomaly, particle))
        {
            ChangeAnomalySeverity(anomaly, VaryValue(particle.SeverityPerSeverityHit), anomaly.Comp);
        }
        if (IsWeakeningParticle(anomaly, particle))
        {
            ChangeAnomalyHealth(anomaly, VaryValue(particle.HealthPerWeakeningeHit), anomaly.Comp);
            ChangeAnomalyStability(anomaly, VaryValue(particle.StabilityPerWeakeningeHit), anomaly.Comp);
        }
        if (IsTransformationParticle(anomaly, particle))
        {
            ChangeAnomalySeverity(anomaly, VaryValue(particle.SeverityPerSeverityHit), anomaly.Comp);
            if (_random.Prob(anomaly.Comp.Continuity))
                SetRandomBehavior(anomaly);
        }

        var ev = new AnomalyAffectedByParticleEvent(anomaly, args.OtherEntity);
        RaiseLocalEvent(anomaly, ref ev);
    }

    /// <summary>
    /// Sets <see cref="AnomalyComponent.CurrentBehavior"/> to random behaviour.
    /// </summary>
    [PublicAPI]
    public void SetRandomBehavior(Entity<AnomalyComponent> anomaly)
    {
        SetBehavior(anomaly, GetRandomBehavior());
    }

    /// <summary> Checks if provided particle should provide transformation effect on artifact. </summary>
    [PublicAPI]
    public bool IsTransformationParticle(Entity<AnomalyComponent> anomaly, AnomalousParticleComponent particle)
    {
        return particle.ParticleType == anomaly.Comp.TransformationParticleType || particle.TransmutationOverride;
    }

    /// <summary> Checks if provided particle should provide weakening effect on artifact. </summary>
    [PublicAPI]
    public bool IsWeakeningParticle(Entity<AnomalyComponent> anomaly, AnomalousParticleComponent particle)
    {
        return particle.ParticleType == anomaly.Comp.WeakeningParticleType || particle.WeakeningOverride;
    }

    /// <summary> Checks if provided particle should provide severity increasing effect on artifact. </summary>
    [PublicAPI]
    public bool IsSeverityParticle(Entity<AnomalyComponent> anomaly, AnomalousParticleComponent particle)
    {
        return particle.ParticleType == anomaly.Comp.SeverityParticleType || particle.SeverityOverride;
    }

    /// <summary> Checks if provided particle should provide destabilization effect on artifact. </summary>
    [PublicAPI]
    public bool IsDestabilizationParticle(Entity<AnomalyComponent> anomaly, AnomalousParticleComponent particle)
    {
        return particle.ParticleType == anomaly.Comp.DestabilizingParticleType || particle.DestabilzingOverride;
    }

    /// <summary>
    /// Sets continuity to provided value (clamped between min and max values that anomaly allows). </summary>
    public void SetContinuity(EntityUid ent, AnomalyComponent anomalyComp, float continuity)
    {
        anomalyComp.Continuity =
            MathHelper.Clamp(continuity, anomalyComp.MinContinuity, anomalyComp.MaxContinuity);
    }

    /// <summary> Resets the continuity value of the specified anomaly to its initial state. </summary>
    public void ResetContinuity(EntityUid ent, AnomalyComponent anomalyComp)
    {
        anomalyComp.Continuity = anomalyComp.InitialContinuity;
    }

    /// <summary>
    /// Gets the amount of research points generated per second for an anomaly.
    /// </summary>
    /// <returns>The amount of points</returns>
    public int GetAnomalyPointValue(EntityUid anomaly, AnomalyComponent? component = null)
    {
        if (!Resolve(anomaly, ref component, false))
            return 0;

        var multiplier = 1f;
        if (component.Stability > component.GrowthThreshold)
            multiplier = component.GrowingPointMultiplier; //more points for unstable

        //penalty of up to 50% based on health
        multiplier *= MathF.Pow(1.5f, component.Health) - 0.5f;

        //Apply behavior modifier
        if (component.CurrentBehavior != null)
        {
            var behavior = ProtoMan.Index(component.CurrentBehavior.Value);
            multiplier *= behavior.EarnPointModifier;
        }

        var severityValue = 1 / (1 + MathF.Pow(MathF.E, -7 * (component.Severity - 0.5f)));

        return (int) ((component.MaxPointsPerSecond - component.MinPointsPerSecond) * severityValue * multiplier) + component.MinPointsPerSecond;
    }

    /// <summary>
    /// Gets the localized name of a particle.
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public string GetParticleLocale(AnomalousParticleType type)
    {
        return type switch
        {
            AnomalousParticleType.Delta => Loc.GetString("anomaly-particles-delta"),
            AnomalousParticleType.Epsilon => Loc.GetString("anomaly-particles-epsilon"),
            AnomalousParticleType.Zeta => Loc.GetString("anomaly-particles-zeta"),
            AnomalousParticleType.Sigma => Loc.GetString("anomaly-particles-sigma"),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateGenerator();
        UpdateVessels();
    }

    #region Behavior
    private string GetRandomBehavior()
    {
        var weightList = ProtoMan.Index(WeightListProto);
        return weightList.Pick(_random);
    }

    /// <summary>
    /// Sets anomaly behaviour.
    /// </summary>
    /// <param name="anomaly"> Anomaly entity. </param>
    /// <param name="behaviorProto"> Prototype of behaviour to be set. </param>
    public void SetBehavior(Entity<AnomalyComponent> anomaly, ProtoId<AnomalyBehaviorPrototype>? behaviorProto)
    {
        var oldBehavior = anomaly.Comp.CurrentBehavior;
        if (oldBehavior == behaviorProto)
            return;

        if (oldBehavior != null)
            RemoveBehavior(anomaly, oldBehavior.Value);

        anomaly.Comp.CurrentBehavior = behaviorProto;

        if (behaviorProto is { } nextBehavior)
        {
            var behavior = ProtoMan.Index(nextBehavior);
            EntityManager.AddComponents(anomaly, behavior.Components);
        }

        var ev = new AnomalyBehaviorChangedEvent(anomaly, oldBehavior, behaviorProto);
        RaiseLocalEvent(anomaly, ref ev, true);
    }

    private void RemoveBehavior(Entity<AnomalyComponent> anomaly, ProtoId<AnomalyBehaviorPrototype> behaviorProto)
    {
        if (anomaly.Comp.CurrentBehavior == null)
            return;

        var behavior = ProtoMan.Index(behaviorProto);

        EntityManager.RemoveComponents(anomaly, behavior.Components);
    }
    #endregion

    #region Information
    /// <summary>
    /// Get a formatted message with a summary of all anomaly information for putting on a UI.
    /// </summary>
    public FormattedMessage GetScannerMessage(AnomalyScannerComponent component)
    {
        var msg = new FormattedMessage();
        if (component.ScannedAnomaly is not { } anomaly || !TryComp<AnomalyComponent>(anomaly, out var anomalyComp))
        {
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-no-anomaly"));
            return msg;
        }

        TryComp<SecretDataAnomalyComponent>(anomaly, out var secret);

        //Severity
        if (secret != null && secret.Secret.Contains(AnomalySecretData.Severity) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-severity-percentage-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-severity-percentage", ("percent", anomalyComp.Severity.ToString("P")));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.Severity))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }
        msg.PushNewline();

        //Stability
        if (HasComp<AnomalySabotagedComponent>(anomaly) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-stability-medium"));
        else if (secret != null && secret.Secret.Contains(AnomalySecretData.Stability) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-stability-unknown"));
        else
        {
            string stateLoc;
            if (anomalyComp.Stability < anomalyComp.DecayThreshold)
                stateLoc = Loc.GetString("anomaly-scanner-stability-low");
            else if (anomalyComp.Stability > anomalyComp.GrowthThreshold)
                stateLoc = Loc.GetString("anomaly-scanner-stability-high");
            else
                stateLoc = Loc.GetString("anomaly-scanner-stability-medium");

            if (secret != null && secret.Secret.Contains(AnomalySecretData.Stability))
            {
                stateLoc += " " + Loc.GetString("anomaly-secret-admin");
            } else if (HasComp<AnomalySabotagedComponent>(anomaly))
            {
                stateLoc += " " + Loc.GetString("anomaly-sabotage-admin");
            }
            msg.AddMarkupOrThrow(stateLoc);
        }
        msg.PushNewline();

        //Point output
        if (secret != null && secret.Secret.Contains(AnomalySecretData.OutputPoint) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-point-output-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-point-output", ("point", GetAnomalyPointValue(anomaly, anomalyComp)));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.OutputPoint))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }
        msg.PushNewline();
        msg.PushNewline();

        //Particles title
        msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-particle-readout"));
        msg.PushNewline();

        //Danger
        if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleDanger) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-particle-danger-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-particle-danger", ("type", GetParticleLocale(anomalyComp.SeverityParticleType)));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleDanger))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }
        msg.PushNewline();

        //Unstable
        if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleUnstable) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-particle-unstable-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-particle-unstable", ("type", GetParticleLocale(anomalyComp.DestabilizingParticleType)));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleUnstable))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }
        msg.PushNewline();

        //Containment
        if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleContainment) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-particle-containment-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-particle-containment", ("type", GetParticleLocale(anomalyComp.WeakeningParticleType)));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleContainment))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }
        msg.PushNewline();

        //Transformation
        if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleTransformation) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-particle-transformation-unknown"));
        else
        {
            var text = Loc.GetString("anomaly-scanner-particle-transformation", ("type", GetParticleLocale(anomalyComp.TransformationParticleType)));
            if (secret != null && secret.Secret.Contains(AnomalySecretData.ParticleTransformation))
                text += " " + Loc.GetString("anomaly-secret-admin");
            msg.AddMarkupOrThrow(text);
        }


        //Behavior
        msg.PushNewline();
        msg.PushNewline();
        var behaviorTitle = Loc.GetString("anomaly-behavior-title");
        if (secret != null && secret.Secret.Contains(AnomalySecretData.Behavior) && component.IgnoreSecret)
            behaviorTitle += " " + Loc.GetString("anomaly-secret-admin");
        msg.AddMarkupOrThrow(behaviorTitle);
        msg.PushNewline();

        if (secret != null && secret.Secret.Contains(AnomalySecretData.Behavior) && !component.IgnoreSecret)
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-behavior-unknown"));
        else
        {
            if (anomalyComp.CurrentBehavior != null)
            {
                var behavior = ProtoMan.Index(anomalyComp.CurrentBehavior.Value);

                msg.AddMarkupOrThrow("- " + Loc.GetString(behavior.Description));
                msg.PushNewline();
                var mod = Math.Floor((behavior.EarnPointModifier) * 100);
                msg.AddMarkupOrThrow("- " + Loc.GetString("anomaly-behavior-point", ("mod", mod)));
            }
            else
            {
                msg.AddMarkupOrThrow(Loc.GetString("anomaly-behavior-balanced"));
            }
        }

        //The timer at the end here is actually added in the ui itself.
        return msg;
    }
    #endregion
}
