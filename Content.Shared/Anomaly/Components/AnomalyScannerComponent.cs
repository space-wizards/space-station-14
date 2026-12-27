using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.Anomaly.Components;

/// <summary>
/// This is used for scanning anomalies and
/// displaying information about them in the ui
/// </summary>
[RegisterComponent, Access(typeof(AnomalyScannerSystem))]
[NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class AnomalyScannerComponent : Component
{
    /// <summary>
    /// The anomaly that was last scanned by this scanner.
    /// </summary>
    [ViewVariables]
    public EntityUid? ScannedAnomaly;

    /// <summary>
    /// Last known state of the scanned anomaly.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public AnomalyScannerData? Data;

    /// <summary>
    /// How long the scan takes
    /// </summary>
    [DataField]
    public float ScanDoAfterDuration = 5;

    /// <summary>
    /// The sound plays when the scan finished
    /// </summary>
    [DataField]
    public SoundSpecifier? CompleteSound = new SoundPathSpecifier("/Audio/Items/beep.ogg");

    /// <summary>
    /// Whether to ignore the secret data on the anomaly.
    /// </summary>
    [DataField]
    public bool IgnoreSecret;

    [DataField]
    public LocId DoAfterExamineText = "anomaly-scanner-doafter-examine";
}
