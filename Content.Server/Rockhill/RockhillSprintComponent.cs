namespace Content.Server.Rockhill;

[RegisterComponent]
public sealed partial class RockhillSprintComponent : Component
{
    [DataField] public float SprintCostPerTile = 2f;
    [DataField] public float RecoveryPerSecond = 12f;
    [DataField] public float RecoveryDelay = 5f;

    // No training system yet; default to zero, matching untrained Redmoon characters.
    [DataField] public int Athletics;

    public float Current;
    public float Energy;
    public float RecoveryRemaining;
    public bool Active;
    public EntityUid? Action;
}
