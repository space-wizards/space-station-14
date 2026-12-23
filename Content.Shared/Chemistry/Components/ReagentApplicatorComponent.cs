using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Chemistry.Components;

/// <summary>
/// This entity will exhaust a specific reagent to apply a status effect to the target.
/// </summary>
/// <remarks>
/// This should really just be a vehicle for touch reactions but that requires deep refactors.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ApplicatorBottleSystem))]
public sealed partial class ReagentApplicatorComponent : Component
{
    /// <summary>
    /// The status effect getting applied.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public EntProtoId<StatusEffectComponent> Status;

    /// <summary>
    /// The reagent getting consumed.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<ReagentPrototype> Reagent;

    /// <summary>
    /// Solution on the entity that contains the reagent.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Solution = "drink";

    /// <summary>
    /// Reagent consumption per use.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 Consumption = FixedPoint2.New(10);

    /// <summary>
    /// Duration per unit.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan DurationPerUnit = TimeSpan.FromSeconds(6);

    /// <summary>
    /// If true, the status is set to the applied duration.
    /// If false, the status is added to the current duration.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Refresh = true;

    /// <summary>
    /// Noise made when applied.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SoundSpecifier Squeeze = new SoundPathSpecifier("/Audio/Items/squeezebottle.ogg");

    /// <summary>
    /// Short text displayed in the verb menu.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId VerbText = "reagent-applicator-verb-text-generic";

    /// <summary>
    /// Tooltip when the verb is hovered.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId? VerbTooltip;

    /// <summary>
    /// Popup when the application is successful.
    /// </summary>
    /// <value> Parameters passed in:
    /// <list type="bullet">
    ///     <item><c>target</c> - The entity targeted by the applicator.</item>
    /// </list>
    /// </value>
    [DataField, AutoNetworkedField]
    public LocId? Success = "reagent-applicator-success-generic";

    /// <summary>
    /// Popup when the application fails.
    /// </summary>
    /// <value> Parameters passed in:
    /// <list type="bullet">
    ///     <item><c>target</c> - The entity targeted by the applicator.</item>
    /// </list>
    /// </value>
    [DataField, AutoNetworkedField]
    public LocId? Failure = "reagent-applicator-failure-generic";
}
