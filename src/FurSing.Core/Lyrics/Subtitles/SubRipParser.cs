namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lector de SubRip (.srt): índice opcional, línea de tiempos y una o más líneas de texto.</summary>
internal static class SubRipParser
{
    public static ParsedSubtitles Parse(string text, ReadContext context)
    {
        var result = new ParsedSubtitles();
        foreach (var block in CueBlock.Blocks(context.Lines(text)))
        {
            if (!CueBlock.TryAdd(result, context, block))
                context.Skip();
        }

        return result;
    }
}
