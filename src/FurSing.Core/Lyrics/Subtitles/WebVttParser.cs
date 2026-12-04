namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lector de WebVTT (.vtt): cabecera, bloques NOTE, STYLE y REGION que se saltan, identificadores y ajustes opcionales.</summary>
internal static class WebVttParser
{
    private static readonly string[] SkippedBlocks = ["WEBVTT", "NOTE", "STYLE", "REGION"];

    public static ParsedSubtitles Parse(string text, ReadContext context)
    {
        var result = new ParsedSubtitles();
        foreach (var block in CueBlock.Blocks(context.Lines(text)))
        {
            if (!CueBlock.HasArrow(block) && IsSkippedBlock(block[0]))
                continue;

            if (!CueBlock.TryAdd(result, context, block))
                context.Skip();
        }

        return result;
    }

    private static bool IsSkippedBlock(string firstLine)
    {
        var line = firstLine.TrimStart();
        return SkippedBlocks.Any(name => line.StartsWith(name, StringComparison.Ordinal)
            && (line.Length == name.Length || char.IsWhiteSpace(line[name.Length])));
    }
}
