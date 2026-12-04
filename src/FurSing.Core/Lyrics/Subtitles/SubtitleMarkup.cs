using System.Net;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Quita las etiquetas de SubRip, WebVTT y LRC; las marcas de tiempo internas pasan a <see cref="TimedText"/>.</summary>
internal static class SubtitleMarkup
{
    private const int MaxTagLength = 200;

    private const int MaxEntityLength = 10;

    /// <param name="lrcTimes">Las marcas <c>mm:ss:xx</c> de dos dos puntos son minutos, segundos y centésimas (LRC), no horas.</param>
    public static void Append(TimedText target, string text, bool lrcTimes = false)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '<' && text.IndexOf('>', i + 1) is var close and > 0 && close - i <= MaxTagLength)
            {
                var inner = text.AsSpan(i + 1, close - i - 1);
                if (lrcTimes ? SubtitleTime.TryParseLrc(inner, out var ms) : SubtitleTime.TryParse(inner, out ms))
                {
                    target.Mark(ms);
                    i = close;
                    continue;
                }

                if (inner.Length > 0 && (char.IsLetter(inner[0]) || inner[0] == '/'))
                {
                    i = close;
                    continue;
                }
            }
            else if (c == '{' && i + 1 < text.Length && text[i + 1] == '\\' && text.IndexOf('}', i + 1) is var brace and > 0)
            {
                i = brace;
                continue;
            }
            else if (c == '&' && DecodeEntity(text, i) is { } decoded)
            {
                target.Append(decoded.Text);
                i = decoded.End;
                continue;
            }

            target.Append(c);
        }
    }

    private static (string Text, int End)? DecodeEntity(string text, int start)
    {
        var end = text.IndexOf(';', start + 1, Math.Min(MaxEntityLength, text.Length - start - 1));
        if (end < 0)
            return null;

        var entity = text.Substring(start, end - start + 1);
        var decoded = WebUtility.HtmlDecode(entity);

        // Una entidad desconocida vuelve igual y se deja como texto.
        return decoded.Length is >= 1 and <= 2 && decoded != entity ? (decoded, end) : null;
    }
}
