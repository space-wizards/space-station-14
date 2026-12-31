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
    private void OnStripItemAttemptedEvent(EntityUid uid,
        StrippableComponent component,
        ref StripItemAttemptedEvent args)
    {
        if (!HasComp<ActiveNPCComponent>(uid))
            return;

        if (!TryComp<HTNComponent>(uid, out var htn) || !htn.Enabled)
            return;

        _pointCommand.ResetPlan(htn);
    }
}
