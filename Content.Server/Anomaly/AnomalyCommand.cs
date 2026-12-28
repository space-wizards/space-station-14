using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.Anomaly.Components;
using Content.Shared.Anomaly.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Toolshed;

namespace Content.Server.Anomaly;

/// <summary> Anomaly debug commands. </summary>
[ToolshedCommand, AdminCommand(AdminFlags.Debug)]
public sealed partial class AnomalyCommand : ToolshedCommand
{
    private ServerAnomalySystem? _anomaly;

    /// <summary> Triggers anomaly pulse. </summary>
    [CommandImplementation("pulse"), AdminCommand(AdminFlags.Fun)]
    private void PulseAnomalyCommand(Entity<AnomalyComponent> ent)
    {
        _anomaly ??= Sys<ServerAnomalySystem>();
        _anomaly.DoAnomalyPulse(ent, ent);
    }

    /// <summary> Pushes anomaly into supercritical state. </summary>
    [CommandImplementation("supercritical"), AdminCommand(AdminFlags.Fun)]
    private void SupercriticalAnomalyCommand(Entity<AnomalyComponent> ent)
    {
        _anomaly ??= Sys<ServerAnomalySystem>();
        _anomaly.StartSupercriticalEvent((ent, ent));
    }

    [CommandImplementation("setbehavior"), AdminCommand(AdminFlags.Fun)]
    private void SetBehaviorCommand(Entity<AnomalyComponent> ent, ProtoId<AnomalyBehaviorPrototype> behaviorProto)
    {
        _anomaly ??= Sys<ServerAnomalySystem>();
        _anomaly.SetBehavior(ent, behaviorProto);
    }
}
