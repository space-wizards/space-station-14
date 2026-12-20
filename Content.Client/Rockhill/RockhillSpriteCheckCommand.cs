#if DEBUG
using Content.Shared.Rockhill;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Shared.Console;

namespace Content.Client.Rockhill;

/// <summary>Inspect the replicated marker and sprite of a known entity in the Debug client.</summary>
public sealed partial class RockhillSpriteCheckCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _players = default!;

    public string Command => "rockhill_spritecheck";
    public string Description => "Reports a local Rockhill sprite's visibility and concealment marker.";
    public string Help => "Usage: rockhill_spritecheck <network entity id>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1 || !NetEntity.TryParse(args[0], out var id))
        {
            shell.WriteError(Help);
            return;
        }

        if (!_entities.TryGetEntity(id, out var uid))
        {
            shell.WriteLine($"Rockhill client: id={id} is absent from this client's view.");
            return;
        }

        var concealed = RockhillConcealmentComponent.IsConcealed(_entities, uid.Value);
        var visible = _entities.TryGetComponent<SpriteComponent>(uid, out var sprite) ? sprite.Visible.ToString() : "none";
        var opacity = _entities.System<RockhillConcealmentSystem>().GetObserverOpacity(uid.Value);
        shell.WriteLine(
            $"Rockhill client: id={id} owner={_players.LocalEntity == uid} marker={concealed} spriteVisible={visible} observerOpacity={opacity:P0}");
    }
}
#endif
