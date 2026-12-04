namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lo que se pudo leer de un archivo de subtítulos.</summary>
/// <param name="SkippedCues">Entradas que no se pudieron leer, incluidas las que superan los límites.</param>
public sealed record SubtitleImport(
    SubtitleFormat Format,
    IReadOnlyList<ImportedLine> Lines,
    string? Title,
    string? Artist,
    string? Album,
    int SkippedCues);
