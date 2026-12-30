using System.Text.Json;
using Content.Server.Administration.Managers;

namespace Content.Server.Administration.Logs.Converters;

/// <summary>
/// Writes the entity's ID, or an object with the ID and user ID if it is controlled by a player.
/// The name and prototype are left out as they are already in the log message.
/// </summary>
[AdminLogConverter]
public sealed partial class EntityStringRepresentationConverter : AdminLogConverter<EntityStringRepresentation>
{
    [Dependency] private IAdminManager _adminManager = default!;

    public override void Write(Utf8JsonWriter writer, EntityStringRepresentation value, JsonSerializerOptions options)
    {
        if (value.Session == null)
        {
            writer.WriteNumberValue(value.Uid.Id);
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("id", value.Uid.Id);
        writer.WriteString("player", value.Session.UserId.UserId);

        if (_adminManager.IsAdmin(value.Session))
        {
            writer.WriteBoolean("admin", true);
        }

        writer.WriteEndObject();
    }
}
