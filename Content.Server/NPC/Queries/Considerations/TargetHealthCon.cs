using Content.Shared.Mobs;

namespace Content.Server.NPC.Queries.Considerations;

/// <summary>
/// Returns linearly from 1f to 0f, with 1 at full HP dropping to 0 when at or exceeding <see cref="TargetState"/>.
/// </summary>
public sealed partial class TargetHealthCon : UtilityConsideration
{
    /// <summary>
    /// Which MobState the consideration returns 0f at, defaults to choosing earliest incapacitating MobState
    /// </summary>
    [DataField]
    public MobState TargetState = MobState.Invalid;
}
