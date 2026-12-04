using System.Text.Json.Serialization;
using FurSing.Core.Languages;

namespace FurSing.Core.Model;

/// <summary>Proyecto de karaoke: todo lo que se guarda en un archivo <c>.fursing</c>.</summary>
public sealed class KaraokeProject
{
    public SongMetadata Metadata { get; set; } = new();

    /// <summary>Idiomas de la letra como códigos ISO 639-1, de 1 a 3 y con el principal primero.</summary>
    public List<string> Languages { get; set; } = [LanguageCodes.Default];

    /// <summary>Idioma principal de la letra; no se guarda, es un atajo a <see cref="Languages"/>.</summary>
    [JsonIgnore]
    public string Language
    {
        get => Languages.Count > 0 ? Languages[0] : LanguageCodes.Default;
        set => Languages = [.. LanguageCodes.Normalize([value])];
    }

    /// <summary>Audio de la canción; <c>null</c> mientras no se haya cargado ninguno.</summary>
    public AudioReference? Audio { get; set; }

    /// <summary>Frases de la letra, en el orden en que se cantan.</summary>
    public List<LyricLine> Lines { get; set; } = [];

    public KaraokeStyle Style { get; set; } = new();

    public ExportSettings Export { get; set; } = new();

    /// <summary>Tarjeta de título del inicio; nunca es <c>null</c>.</summary>
    public TitleCard TitleCard { get; set; } = new();
}
