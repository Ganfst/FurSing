using System.Text.RegularExpressions;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Decide el formato por el contenido y, solo si este no lo decide, por la extensión.</summary>
internal static partial class SubtitleDetector
{
    // Un archivo ajeno a los subtítulos no merece que se lea entero para saber qué es.
    private const int MaxLinesInspected = 2_000;

    private static readonly string[] LrcMetadata = ["ti", "ar", "al", "au", "by", "offset", "length", "re", "ve", "la", "tool", "id"];

    [GeneratedRegex(@"\d+:\d{2}(?::\d{2})?(?:[.,]\d+)?\s*-->\s*\d+:\d{2}")]
    private static partial Regex ArrowLine();

    [GeneratedRegex(@"^\[\d{1,4}:\d{1,2}(?:[.:]\d{1,3})?\]")]
    private static partial Regex LrcTimeTag();

    [GeneratedRegex(@"^\[([a-z]+):", RegexOptions.IgnoreCase)]
    private static partial Regex LrcMetadataTag();

    public static SubtitleFormat Detect(string text, string? fileName)
    {
        var extension = Path.GetExtension(fileName)?.ToLowerInvariant();
        bool subStation = false, arrow = false, lrc = false, first = true;
        var inspected = 0;

        foreach (var raw in ReadContext.EnumerateLines(text, null))
        {
            if (++inspected > MaxLinesInspected)
                break;

            var line = raw.Trim();
            if (line.Length == 0)
                continue;

            if (first && line.StartsWith("WEBVTT", StringComparison.Ordinal))
                return SubtitleFormat.WebVtt;

            first = false;
            if (line.Equals("[Script Info]", StringComparison.OrdinalIgnoreCase)
                || line.Equals("[Events]", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
                subStation = true;
            else if (ArrowLine().IsMatch(line))
                arrow = true;
            else if (LrcTimeTag().IsMatch(line) || IsLrcMetadata(line))
                lrc = true;
        }

        if (subStation)
            return SubtitleFormat.SubStation;

        if (arrow)
            return extension == ".vtt" ? SubtitleFormat.WebVtt : SubtitleFormat.SubRip;

        if (lrc)
            return SubtitleFormat.Lrc;

        return extension switch
        {
            ".srt" => SubtitleFormat.SubRip,
            ".vtt" => SubtitleFormat.WebVtt,
            ".ass" or ".ssa" => SubtitleFormat.SubStation,
            ".lrc" => SubtitleFormat.Lrc,
            _ => SubtitleFormat.PlainText,
        };
    }

    private static bool IsLrcMetadata(string line)
        => LrcMetadataTag().Match(line) is { Success: true } match
            && LrcMetadata.Contains(match.Groups[1].Value, StringComparer.OrdinalIgnoreCase);
}
