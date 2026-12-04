namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Una frase leída de un archivo de subtítulos, con el intervalo de su entrada si lo tiene.</summary>
public sealed record ImportedLine(IReadOnlyList<ImportedWord> Words, int? StartMs, int? EndMs, bool StartsStanza);
