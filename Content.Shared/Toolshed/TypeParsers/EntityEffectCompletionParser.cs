using Content.Shared.EntityEffects;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;
using Robust.Shared.Toolshed;
using Robust.Shared.Toolshed.Syntax;
using Robust.Shared.Toolshed.TypeParsers;

namespace Content.Shared.Toolshed.TypeParsers;

public sealed partial class EntityEffectCompletionParser : CustomCompletionParser<ProtoId<EntityEffectPrototype>>
{
    [Dependency] private IPrototypeManager _prototype = default!;

    public override CompletionResult? TryAutocomplete(ParserContext ctx, CommandArgument? arg)
    {
        var hint = ToolshedCommand.GetArgHint(arg, typeof(ProtoId<EntityEffectPrototype>));
        var completionOptions = CompletionHelper.PrototypeIDs<EntityEffectPrototype>(true, _prototype);
        return CompletionResult.FromHintOptions(completionOptions, hint);
    }
}
