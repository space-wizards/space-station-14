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
    private SharedEntityEffectsSystem? _effectsSystem;

    [CommandImplementation]
    public EntityUid? Add([PipedArgument] EntityUid input, [CommandArgument(typeof(EntityEffectCompletionParser))] ProtoId<EntityEffectPrototype> effect)
    {
        _effectsSystem ??= GetSys<SharedEntityEffectsSystem>();

        _effectsSystem.TryApplyEffect(input, effect);
        return input;
    }

    [CommandImplementation]
    public IEnumerable<EntityUid> Add([PipedArgument] IEnumerable<EntityUid> input, [CommandArgument(typeof(EntityEffectCompletionParser))] ProtoId<EntityEffectPrototype> effect)
    {
        _effectsSystem ??= GetSys<SharedEntityEffectsSystem>();

        foreach (var ent in input)
        {
            _effectsSystem.TryApplyEffect(ent, effect);
            yield return ent;
        }
    }
}
