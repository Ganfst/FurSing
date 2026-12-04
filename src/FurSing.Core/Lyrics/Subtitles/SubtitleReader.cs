namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lee archivos de subtítulos y de letra con tiempos (SubRip, WebVTT, SubStation, LRC) o texto plano.</summary>
public static class SubtitleReader
{
    /// <summary>Distancia entre el fin de una frase y el inicio de la siguiente a partir de la cual empieza otra estrofa.</summary>
    public const int StanzaGapMs = 4_000;

    /// <summary>
    /// Lee el texto ya decodificado (<see cref="LyricsTextDecoder"/> hace la detección de codificación). Las entradas
    /// ilegibles se descartan y se cuentan; un contenido sin ninguna entrada válida da una importación vacía.
    /// </summary>
    public static SubtitleImport Read(string text, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        var format = SubtitleDetector.Detect(text, fileName);
        var context = new ReadContext();
        var parsed = format switch
        {
            SubtitleFormat.SubRip => SubRipParser.Parse(text, context),
            SubtitleFormat.WebVtt => WebVttParser.Parse(text, context),
            SubtitleFormat.SubStation => SubStationParser.Parse(text, context),
            SubtitleFormat.Lrc => LrcParser.Parse(text, context),
            _ => PlainTextParser.Parse(text, context),
        };

        return new SubtitleImport(format, Arrange(parsed.Lines, format), parsed.Title, parsed.Artist, parsed.Album, context.Skipped);
    }

    // El orden de OrderBy es estable: las entradas que empiezan a la vez, y el texto plano (sin tiempos), conservan su orden.
    private static List<ImportedLine> Arrange(List<ImportedLine> parsed, SubtitleFormat format)
    {
        var ordered = parsed.OrderBy(line => line.StartMs ?? int.MaxValue).ToList();
        var lines = new List<ImportedLine>();
        var startsStanza = true;
        ImportedLine? previous = null;

        for (var i = 0; i < ordered.Count; i++)
        {
            var line = ordered[i];
            if (line.Words.Count == 0)
            {
                startsStanza = true;
                continue;
            }

            // En LRC una entrada vacía cierra la frase anterior.
            if (format == SubtitleFormat.Lrc && line.EndMs is null && line.StartMs is { } start
                && i + 1 < ordered.Count && ordered[i + 1] is { Words.Count: 0, StartMs: { } blankAt } && blankAt > start)
                line = line with { EndMs = blankAt };

            var gap = previous is { EndMs: { } previousEnd } && line.StartMs is { } lineStart && lineStart - previousEnd >= StanzaGapMs;
            line = line with { StartsStanza = startsStanza || line.StartsStanza || gap };
            lines.Add(line);
            previous = line;
            startsStanza = false;
        }

        return lines;
    }
}
