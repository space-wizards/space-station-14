using Content.Shared.Charges.Systems;
using Content.Shared.Popups;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Charges.Components;

/// <summary>
/// Specifies the attached action has discrete charges, separate to a cooldown.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(SharedChargesSystem))]
public sealed partial class LimitedChargesComponent : Component
{
    /// <summary>
    /// Localization ID of the popup shown when the entity has no charges left.
    /// </summary>
    [DataField]
    public LocId? OnFailPopup;

    /// <summary>
    /// The type the fail popup should show up as.
    /// </summary>
    [DataField]
    public PopupType OnFailPopupType = PopupType.SmallCaution;

    /// <summary>
    /// Whether to delete the entity with this component when it runs out of charges.
    /// </summary>
    [DataField]
    public bool DeleteWhenEmpty;

    [DataField, AutoNetworkedField]
    public int LastCharges;

    /// <summary>
    ///     The max charges this action has.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MaxCharges = 3;

    /// <summary>
    /// Last time charges was changed. Used to derive current charges.
    /// </summary>
    [DataField(customTypeSerializer:typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan LastUpdate;
}
