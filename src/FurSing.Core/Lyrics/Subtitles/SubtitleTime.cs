using System.Globalization;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Lee los tiempos de los distintos formatos: <c>h:mm:ss,mmm</c>, <c>mm:ss.xx</c>, <c>h:mm:ss.cc</c>.</summary>
internal static class SubtitleTime
{
    public static bool TryParse(ReadOnlySpan<char> text, out int milliseconds)
    {
        milliseconds = 0;
        text = text.Trim();

        Span<Range> parts = stackalloc Range[4];
        var count = text.Split(parts, ':');
        if (count is < 2 or > 3)
            return false;

        var last = text[parts[count - 1]];
        var separator = last.IndexOfAny('.', ',');
        var seconds = separator < 0 ? last : last[..separator];
        var fraction = separator < 0 ? default : last[(separator + 1)..];

        if (!TryDigits(seconds, 3, out var s) || (!fraction.IsEmpty && !IsDigits(fraction)))
            return false;

        if (!TryDigits(text[parts[count - 2]], 7, out var m))
            return false;

        long h = 0;
        if (count == 3 && !TryDigits(text[parts[0]], 7, out h))
            return false;

        long ms = 0;
        for (var i = 0; i < 3; i++)
            ms = ms * 10 + (i < fraction.Length ? fraction[i] - '0' : 0);

        var total = (((h * 60) + m) * 60 + s) * 1000 + ms;
        if (total > int.MaxValue)
            return false;

        milliseconds = (int)total;
        return true;
    }

    /// <summary>Como <see cref="TryParse"/>, pero <c>mm:ss:xx</c> (sin punto) lleva centésimas tras el segundo dos puntos, como aceptan los LRC.</summary>
    public static bool TryParseLrc(ReadOnlySpan<char> text, out int milliseconds)
    {
        text = text.Trim();
        var last = text.LastIndexOf(':');
        if (text.Count(':') == 2 && text.IndexOfAny('.', ',') < 0)
        {
            Span<char> fixedText = stackalloc char[text.Length];
            text.CopyTo(fixedText);
            fixedText[last] = '.';
            return TryParse(fixedText, out milliseconds);
        }

        return TryParse(text, out milliseconds);
    }

    private static bool IsDigits(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (c is < '0' or > '9')
                return false;
        }

        return true;
    }

    private static bool TryDigits(ReadOnlySpan<char> text, int maxLength, out long value)
    {
        value = 0;
        if (text.IsEmpty || text.Length > maxLength || !IsDigits(text))
            return false;

        value = long.Parse(text, CultureInfo.InvariantCulture);
        return true;
    }
}
