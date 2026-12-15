using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.EntityEffects;
using Content.Shared.Toolshed.TypeParsers;
using Robust.Shared.Prototypes;
using Robust.Shared.Toolshed;

namespace Content.Server.Toolshed.Commands.EntityEffects;

[ToolshedCommand, AdminCommand(AdminFlags.VarEdit)]
public sealed class EntityEffectCommand : ToolshedCommand
{
    private SharedEntityEffectsSystem? _statusEffectsSystem;

    [CommandImplementation("add")]
    public EntityUid? Add([PipedArgument] EntityUid input, [CommandArgument(typeof(EntityEffectCompletionParser))] ProtoId<EntityEffectPrototype> effect, float time, float delay = 0)
    {
        _statusEffectsSystem ??= GetSys<SharedEntityEffectsSystem>();

        _statusEffectsSystem.TryApplyEffect(input, effect);
        return input;
    }

    [CommandImplementation("add")]
    public IEnumerable<EntityUid> Add([PipedArgument] IEnumerable<EntityUid> input, [CommandArgument(typeof(EntityEffectCompletionParser))] ProtoId<EntityEffectPrototype> effect, float time, float delay = 0)
    {
        _statusEffectsSystem ??= GetSys<SharedEntityEffectsSystem>();

        foreach (var ent in input)
        {
            _statusEffectsSystem.TryApplyEffect(ent, effect);
            yield return ent;
        }
    }
}
