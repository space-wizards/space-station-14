using Content.Server.Body.Components;

namespace Content.Server.Body.Systems;

/// <summary>
/// This handles...
/// </summary>
public sealed partial class ExhaleVisualsSystem : EntitySystem
{
    /// <inheritdoc/>
    public override void Initialize()
    {

    }

    [SubscribeLocalEvent]
    public void OnExhale(Entity<ExhaleVisualsComponent> ent, ref ExhaledGasEvent args)
    {
        var xform = Transform(ent);
        var dir = xform.LocalRotation.GetCardinalDir();
    }
}
