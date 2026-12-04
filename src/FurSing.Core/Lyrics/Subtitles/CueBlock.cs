namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lo que comparten SubRip y WebVTT: bloques separados por líneas en blanco, con una línea <c>inicio --&gt; fin</c>.</summary>
internal static class CueBlock
{
    public static IEnumerable<List<string>> Blocks(IEnumerable<string> lines)
    {
        var block = new List<string>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                if (block.Count > 0)
                    yield return block;

                block = [];
            }
            else
            {
                // Sin línea en blanco entre entradas: la segunda flecha abre otra y su índice (solo dígitos) va con ella.
                if (line.Contains("-->", StringComparison.Ordinal) && block.Any(l => l.Contains("-->", StringComparison.Ordinal)))
                {
                    if (block.Count - 1 > ArrowIndex(block) && block[^1].Trim().All(char.IsAsciiDigit))
                        block.RemoveAt(block.Count - 1);

                    yield return block;
                    block = [];
                }

                block.Add(line);
            }
        }

        if (block.Count > 0)
            yield return block;
    }

    public static bool HasArrow(List<string> block) => ArrowIndex(block) >= 0;

    /// <summary>Lee la entrada del bloque. Devuelve <c>false</c> si no tiene tiempos válidos; lo que precede a la flecha (índice) se ignora.</summary>
    public static bool TryAdd(ParsedSubtitles result, ReadContext context, List<string> block)
    {
        var arrow = ArrowIndex(block);
        if (arrow < 0)
            return false;

        var line = block[arrow];
        var at = line.IndexOf("-->", StringComparison.Ordinal);
        var right = line[(at + 3)..].TrimStart();
        var space = right.AsSpan().IndexOfAny(' ', '\t');
        var endText = space < 0 ? right.AsSpan() : right.AsSpan(0, space);

        // Tras el fin pueden venir ajustes de posición (WebVTT) o coordenadas (SubRip antiguo): se ignoran.
        if (!SubtitleTime.TryParse(line.AsSpan(0, at), out var start) || !SubtitleTime.TryParse(endText, out var end) || end < start)
            return false;

        var text = new TimedText();
        for (var i = arrow + 1; i < block.Count; i++)
        {
            if (i > arrow + 1)
                text.LineBreak();

            SubtitleMarkup.Append(text, block[i]);
        }

        result.AddCue(context, text, start, end, implicitStartMs: start);
        return true;
    }

    private static int ArrowIndex(List<string> block)
    {
        for (var i = 0; i < block.Count; i++)
        {
            if (block[i].Contains("-->", StringComparison.Ordinal))
                return i;
        }

        return -1;
    }
}
