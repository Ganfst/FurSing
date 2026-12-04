namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Una palabra leída de un archivo de subtítulos; los tiempos son <c>null</c> si el archivo no los da.</summary>
public sealed record ImportedWord(string Text, int? StartMs, int? EndMs);
