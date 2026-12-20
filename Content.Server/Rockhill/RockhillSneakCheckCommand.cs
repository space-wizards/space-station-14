#if DEBUG
using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.Rockhill;
using Robust.Shared.Console;
using Robust.Shared.Light;

namespace Content.Server.Rockhill;

/// <summary>Read-only diagnosis of the current Debug session, not a gameplay command.</summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class RockhillSneakCheckCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;

    public string Command => "rockhill_sneakcheck";
    public string Description => "Reports your server-side Rockhill sneak state.";
    public string Help => "Usage: rockhill_sneakcheck";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 0 || shell.Player?.AttachedEntity is not {} uid ||
            !_entities.TryGetComponent<RockhillSneakComponent>(uid, out var sneak) ||
            !_entities.TryGetComponent<RockhillCharacterStatsComponent>(uid, out var stats))
        {
            shell.WriteError("Run rockhill_sneakcheck as an attached Rockhill character.");
            return;
        }

        var pos = _entities.System<SharedTransformSystem>().GetMapCoordinates(uid);
        var sampled = _entities.System<LightLevelSystem>().TryCalculateLightLevel(uid, out var light);
        var illumination = sampled ? light.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) : "unavailable";
        var concealed = RockhillConcealmentComponent.IsConcealed(_entities, uid);
        var location = FormattableString.Invariant($"map={pos.MapId} pos=({pos.X:F2},{pos.Y:F2})");
        shell.WriteLine($"Rockhill server: id={_entities.GetNetEntity(uid)} {location} " +
            $"light={illumination} active={sneak.Active} marker={concealed} ownerOpacity={stats.SneakOwnerOpacityPercent}%");
    }
}
#endif
