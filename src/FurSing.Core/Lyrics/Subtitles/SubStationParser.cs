namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lector de Advanced SubStation y SubStation (.ass, .ssa): líneas <c>Dialogue:</c> de <c>[Events]</c> y su karaoke.</summary>
internal static class SubStationParser
{
    private const string DialoguePrefix = "Dialogue:";

    private const string FormatPrefix = "Format:";

    private const string TitlePrefix = "Title:";

    private const string AegisubDefaultTitle = "Default Aegisub file";

    // Orden de columnas cuando el archivo no trae su línea Format.
    private static readonly string[] DefaultColumns =
        ["layer", "start", "end", "style", "name", "marginl", "marginr", "marginv", "effect", "text"];

    public static ParsedSubtitles Parse(string text, ReadContext context)
    {
        var result = new ParsedSubtitles();
        var columns = DefaultColumns;
        string? section = null;

        foreach (var raw in context.Lines(text))
        {
            var line = raw.Trim();
            if (line.Length == 0)
                continue;

            if (line[0] == '[')
            {
                section = line;
                continue;
            }

            var inEvents = section is null || section.Equals("[Events]", StringComparison.OrdinalIgnoreCase);
            if (section is not null && section.Equals("[Script Info]", StringComparison.OrdinalIgnoreCase)
                && line.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase))
            {
                var title = line[TitlePrefix.Length..].Trim();
                if (title.Length > 0 && !title.Equals(AegisubDefaultTitle, StringComparison.OrdinalIgnoreCase))
                    result.Title = title;
            }
            else if (inEvents && line.StartsWith(FormatPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var declared = line[FormatPrefix.Length..].Split(',').Select(c => c.Trim().ToLowerInvariant()).ToArray();
                if (declared.Contains("start") && declared.Contains("end") && declared.Contains("text"))
                    columns = declared;
            }
            else if (inEvents && line.StartsWith(DialoguePrefix, StringComparison.OrdinalIgnoreCase) && !AddDialogue(result, context, columns, line[DialoguePrefix.Length..]))
            {
                context.Skip();
            }
        }

        return result;
    }

    private static bool AddDialogue(ParsedSubtitles result, ReadContext context, string[] columns, string fields)
    {
        // El texto es la última columna y puede llevar comas: no se corta más allá de ella.
        var parts = fields.Split(',', columns.Length);
        if (parts.Length < columns.Length)
            return false;

        if (!SubtitleTime.TryParse(parts[Array.IndexOf(columns, "start")], out var start)
            || !SubtitleTime.TryParse(parts[Array.IndexOf(columns, "end")], out var end)
            || end < start)
            return false;

        var cue = new TimedText();
        AssMarkup.Append(cue, parts[Array.IndexOf(columns, "text")].Trim(), start);
        result.AddCue(context, cue, start, end, implicitStartMs: null);
        return true;
    }
}
