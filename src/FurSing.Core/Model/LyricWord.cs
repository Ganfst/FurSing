using System.Text.Json.Serialization;

namespace FurSing.Core.Model;

/// <summary>Una palabra de la letra, con su puntuación, y el tramo de audio en el que se canta.</summary>
public sealed class LyricWord
{
    public required string Text { get; set; }

    /// <summary>Inicio en milisegundos; <c>null</c> si la palabra aún no está sincronizada.</summary>
    public int? StartMs { get; set; }

    /// <summary>Fin en milisegundos; <c>null</c> si la palabra aún no está sincronizada.</summary>
    public int? EndMs { get; set; }

    /// <summary>Efecto propio de la palabra; <c>null</c> usa el del estilo del proyecto.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WordEffect? Effect { get; set; }
}
