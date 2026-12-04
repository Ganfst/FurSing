namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lector de texto plano: una frase por línea y estrofas separadas por líneas en blanco, como <see cref="LyricsParser"/>.</summary>
internal static class PlainTextParser
{
    public static ParsedSubtitles Parse(string text, ReadContext context)
    {
        var result = new ParsedSubtitles();
        var startsStanza = true;
        // LyricsParser también corta en U+2028, U+2029, U+0085 y salto de página; aquí se corta igual para no perder texto.
        foreach (var raw in context.Lines(text).SelectMany(l => l.ReplaceLineEndings("\n").Split('\n')))
        {
            if (LyricsParser.Parse(raw) is not [{ } line, ..])
            {
                startsStanza = true;
                continue;
            }

            if (!context.TryReserveCue())
                continue;

            result.Lines.Add(new ImportedLine(line.Words.Select(w => new ImportedWord(w.Text, null, null)).ToList(), null, null, startsStanza));
            startsStanza = false;
        }

        return result;
    }
}
