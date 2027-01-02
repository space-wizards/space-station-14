using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Lobby Playtime Comment visibility
    /// </summary>
    public static readonly CVarDef<bool> DisableLobbyPlaytimeComment =
        CVarDef.Create("ui.disable_lobby_playtime_comment", false, CVar.ARCHIVE | CVar.CLIENTONLY);
}
