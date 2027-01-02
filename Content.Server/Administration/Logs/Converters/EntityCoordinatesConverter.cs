using System.Text.Json;
using Robust.Shared.Map;

namespace Content.Server.Administration.Logs.Converters;

/// <summary>
/// Writes the parent's ID and the position on it, rounded to two decimals.
/// </summary>
[AdminLogConverter]
public sealed class EntityCoordinatesConverter : AdminLogConverter<EntityCoordinates>
{
    public override void Write(Utf8JsonWriter writer, EntityCoordinates value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("parent", value.EntityId.Id);
        writer.WriteNumber("x", MathF.Round(value.X, 2));
        writer.WriteNumber("y", MathF.Round(value.Y, 2));
        writer.WriteEndObject();
    }
}
