using Content.Shared.DeviceLinking;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Xenoarchaeology.Equipment.Components;

/// <summary>
/// A machine that is combined and linked to the <see cref="AnalysisConsoleComponent"/>
/// in order to analyze artifacts and extract points.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ArtifactAnalyzerComponent : Component
{
    /// <summary>
    /// How long it takes to analyze an artifact
    /// </summary>
    [DataField]
    public TimeSpan AnalysisDuration = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The artifacts currently placed on this analyzer.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<EntityUid> CurrentArtifacts = new();

    /// <summary>
    /// The corresponding console entity.
    /// Can be null if not linked.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Console;

    /// <summary>
    /// Marker, if artifact graph data is ready for printing.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool ReadyToPrint = false;

    /// <summary>
    /// The machine linking port for linking the analyzer with the console.
    /// </summary>
    [DataField]
    public ProtoId<SinkPortPrototype> LinkingPort = "ArtifactAnalyzerReceiver";
}
