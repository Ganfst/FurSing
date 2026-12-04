using System.Globalization;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lector de LRC (.lrc), con varias etiquetas de tiempo por línea, metadatos y palabras con tiempo (LRC mejorado).</summary>
internal static class LrcParser
{
    public static ParsedSubtitles Parse(string text, ReadContext context)
    {
        var result = new ParsedSubtitles();
        var offsetMs = 0;
        var blankBefore = false;

        foreach (var raw in context.Lines(text))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                blankBefore = true;
                continue;
            }

            var stamps = new List<int>();
            var sawMetadata = false;
            var position = 0;
            while (position < line.Length && line[position] == '[' && line.IndexOf(']', position) is var close and > 0)
            {
                var tag = line.AsSpan(position + 1, close - position - 1);
                if (tag.Length > 0 && char.IsDigit(tag[0]) && SubtitleTime.TryParseLrc(tag, out var stamp))
                {
                    stamps.Add(stamp);
                }
                else if (TryMetadata(tag, result, ref offsetMs))
                {
                    sawMetadata = true;
                }
                else
                {
                    break;
                }

                position = close + 1;
            }

            var rest = line[position..];
            if (stamps.Count == 0)
            {
                if (!sawMetadata || rest.Length > 0)
                    context.Skip();

                continue;
            }

            AddLine(result, context, stamps, rest, blankBefore);
            blankBefore = false;
        }

        if (offsetMs != 0)
            ApplyOffset(result, offsetMs);

        return result;
    }

    private static void AddLine(ParsedSubtitles result, ReadContext context, List<int> stamps, string rest, bool startsStanza)
    {
        var markup = new TimedText();
        SubtitleMarkup.Append(markup, rest, lrcTimes: true);

        // Las marcas internas son absolutas respecto a la primera etiqueta; en las repeticiones se desplazan.
        var lines = markup.Build(stamps[0], null, implicitStartMs: stamps[0]);
        foreach (var stamp in stamps)
        {
            if (!context.TryReserveCue())
                return;

            var delta = stamp - stamps[0];
            if (lines.Count == 0)
            {
                result.Lines.Add(new ImportedLine([], stamp, null, startsStanza));
            }
            else
            {
                var words = lines[0].Select(w => new ImportedWord(w.Text, Shift(w.StartMs, delta), Shift(w.EndMs, delta))).ToList();
                result.Lines.Add(new ImportedLine(words, stamp, null, startsStanza));
            }

            startsStanza = false;
        }
    }

    private static bool TryMetadata(ReadOnlySpan<char> tag, ParsedSubtitles result, ref int offsetMs)
    {
        var colon = tag.IndexOf(':');
        if (colon <= 0)
            return false;

        var name = tag[..colon].Trim();
        foreach (var c in name)
        {
            if (!char.IsLetter(c))
                return false;
        }

        var value = tag[(colon + 1)..].Trim().ToString();
        if (name.Equals("ti", StringComparison.OrdinalIgnoreCase))
            result.Title = value.Length > 0 ? value : null;
        else if (name.Equals("ar", StringComparison.OrdinalIgnoreCase))
            result.Artist = value.Length > 0 ? value : null;
        else if (name.Equals("al", StringComparison.OrdinalIgnoreCase))
            result.Album = value.Length > 0 ? value : null;
        else if (name.Equals("offset", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var offset))
            offsetMs = offset;

        return true;
    }

    // El desplazamiento positivo adelanta la letra, como lo define LRC.
    private static void ApplyOffset(ParsedSubtitles result, int offsetMs)
    {
        for (var i = 0; i < result.Lines.Count; i++)
        {
            var line = result.Lines[i];
            var words = line.Words.Select(w => new ImportedWord(w.Text, Shift(w.StartMs, -offsetMs), Shift(w.EndMs, -offsetMs))).ToList();
            result.Lines[i] = line with { Words = words, StartMs = Shift(line.StartMs, -offsetMs), EndMs = Shift(line.EndMs, -offsetMs) };
        }
    }

    private static int? Shift(int? ms, int delta) => ms is { } value ? (int)Math.Clamp((long)value + delta, 0, int.MaxValue) : null;
}
