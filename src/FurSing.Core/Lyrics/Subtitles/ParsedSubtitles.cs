namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Resultado de un lector de formato, antes de ordenar las entradas y decidir las estrofas.</summary>
/// <remarks>Una línea sin palabras es una entrada vacía: marca el final de una estrofa y, en LRC, el fin de la anterior.</remarks>
internal sealed class ParsedSubtitles
{
    public List<ImportedLine> Lines { get; } = [];

    public string? Title { get; set; }

    public string? Artist { get; set; }

    public string? Album { get; set; }

    /// <summary>Añade una entrada con su intervalo. Un fin que no pasa del inicio se descarta y las palabras quedan a repartir.</summary>
    public void AddCue(ReadContext context, TimedText text, int start, int? end, int? implicitStartMs, bool startsStanza = false)
    {
        if (!context.TryReserveCue())
            return;

        var cueEnd = end is { } e && e > start ? e : (int?)null;
        var lines = text.Build(start, cueEnd, implicitStartMs);
        if (lines.Count == 0)
        {
            Lines.Add(new ImportedLine([], start, cueEnd, startsStanza));
            return;
        }

        foreach (var words in lines)
        {
            Lines.Add(new ImportedLine(words, start, cueEnd, startsStanza));
            startsStanza = false;
        }
    }
}
