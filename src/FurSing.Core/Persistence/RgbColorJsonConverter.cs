using System.Text.Json;
using System.Text.Json.Serialization;
using FurSing.Core.Model;

namespace FurSing.Core.Persistence;

internal sealed class RgbColorJsonConverter : JsonConverter<RgbColor>
{
    public override RgbColor Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && RgbColor.TryParse(reader.GetString(), out var color)
            ? color
            : throw new JsonException("Color no válido: se esperaba una cadena con el formato #RRGGBB.");

    public override void Write(Utf8JsonWriter writer, RgbColor value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
