using Content.Shared.Chameleon.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Chameleon.Components;

/// <summary>
/// Causes Chameleon Items to rapidly shift between various mimicked entities on being EMP'd
/// Requires <see cref="ChameleonItemComponent"/>
/// </summary>

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(SharedChameleonItemSystem))]
public sealed partial class ChameleonItemEMPComponent : Component
{
    /// <summary>
    /// Will component owner be affected by EMP pulses?
    /// </summary>
    [DataField]
    public bool AffectedByEmp = true;

    /// <summary>
    /// Intensity of clothes change on EMP.
    /// Can be interpreted as "How many times clothes will change every second?".
    /// </summary>
    [DataField]
    public int EmpChangeIntensity = 7;

    /// <summary>
    /// Should the EMP-change happen continuously, or only once?
    /// (False = once, True = continuously)
    /// </summary>
    [DataField]
    public bool EmpContinuous = true;

    /// <summary>
    /// When should next EMP-caused appearance change happen?
    /// </summary>
    [AutoPausedField, DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    public TimeSpan NextEmpChange = TimeSpan.Zero;
}
