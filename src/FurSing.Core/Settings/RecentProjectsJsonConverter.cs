using System.Text.Json;
using System.Text.Json.Serialization;

namespace FurSing.Core.Settings;

/// <summary>
/// Lee la lista de proyectos recientes sin dar por malo el archivo entero: un valor que no es una
/// lista se toma como lista vacía y los elementos que no son textos se saltan.
/// </summary>
internal sealed class RecentProjectsJsonConverter : JsonConverter<List<string>>
{
    // Sin esto el serializador no llama al conversor cuando el valor es null y dejaría la lista a null.
    public override bool HandleNull => true;

    public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            // Un objeto se salta entero; un valor suelto ya está leído.
            reader.TrySkip();
            return [];
        }

        var paths = new List<string?>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType == JsonTokenType.String)
                paths.Add(reader.GetString());
            else
                reader.TrySkip();
        }

        return RecentProjectList.Normalize(paths);
    }

    public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var path in RecentProjectList.Normalize(value))
            writer.WriteStringValue(path);
        writer.WriteEndArray();
    }
}
