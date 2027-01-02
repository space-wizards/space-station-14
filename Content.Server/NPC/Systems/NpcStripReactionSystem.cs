using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Shared.NPC;
using Content.Shared.Strip.Components;

namespace Content.Server.NPC.Systems;

/// <summary>
/// Makes an NPC stop and instantly replan into default behavior (usually idle walk)
/// when someone tries to strip an item from its hands or inventory.
/// </summary>
public sealed partial class NpcStripReactionSystem : EntitySystem
{
    [Dependency] private NPCPointCommandSystem _pointCommand = default!;

    [SubscribeLocalEvent]
    private void OnStripItemAttemptedEvent(Entity<NpcStripReactionComponent> ent,
        ref StripItemAttemptedEvent args)
    {
        if (!HasComp<ActiveNPCComponent>(ent))
            return;

        if (!TryComp<HTNComponent>(ent, out var htn) || !htn.Enabled)
            return;

        _pointCommand.ResetPlan(htn);
    }
}
