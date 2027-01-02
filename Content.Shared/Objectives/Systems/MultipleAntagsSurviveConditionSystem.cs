using Content.Shared.Antag;
using Content.Shared.Antag.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;

namespace Content.Shared.Objectives.Systems;

/// <summary>
/// Handles requiring multiple antags of a specified type to remain alive for objective purposes.
/// </summary>
public sealed partial class MultipleAntagsSurviveConditionSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antagSelectionSystem = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    [SubscribeLocalEvent]
    private void OnCheck(Entity<MultipleAntagsSurviveConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (ent.Comp.SelfSurvive && _mind.IsCharacterDeadIc(args.Mind))
        {
            args.Progress = 0f;
            return;
        }

        var count = 0;
        var query = EntityQueryEnumerator<AntagSelectionComponent>();
        while (query.MoveNext(out var gamerule, out var antagSelectionComp))
        {
            foreach (var antagProto in ent.Comp.Antags)
            {
                var minds = _antagSelectionSystem.GetAntagMinds((gamerule, antagSelectionComp), antagProto);

                int aliveMinds = 0;
                foreach (var x in minds)
                {
                    if (_mind.IsCharacterDeadIc(x))
                        continue;

                    aliveMinds++;
                }

                count += aliveMinds;
            }
        }

        args.Progress = (count >= ent.Comp.MinAmount && count <= ent.Comp.MaxAmount) ? 1f : 0f;
    }
}
