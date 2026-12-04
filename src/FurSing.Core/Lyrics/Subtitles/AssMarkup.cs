using System.Text.RegularExpressions;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Quita los bloques <c>{...}</c> y los saltos <c>\N</c> de SubStation y convierte sus etiquetas de karaoke en marcas.</summary>
internal static partial class AssMarkup
{
    // \kf y \ko antes que \k para que la regex no se quede con la primera letra; \K es lo mismo que \kf.
    [GeneratedRegex(@"\\(?:kf|ko|k|K)(\d{1,9})")]
    private static partial Regex Karaoke();

    public static void Append(TimedText target, string text, int cueStartMs)
    {
        long elapsedMs = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '{' && text.IndexOf('}', i + 1) is var close and > 0)
            {
                foreach (Match tag in Karaoke().Matches(text.Substring(i + 1, close - i - 1)))
                {
                    target.Mark(cueStartMs + elapsedMs);
                    elapsedMs += long.Parse(tag.Groups[1].Value) * 10;
                }

                i = close;
            }
            else if (c == '\\' && i + 1 < text.Length && text[i + 1] is 'N' or 'n')
            {
                target.LineBreak();
                i++;
            }
            else if (c == '\\' && i + 1 < text.Length && text[i + 1] == 'h')
            {
                target.Append(' ');
                i++;
            }
            else
            {
                target.Append(c);
            }
        }
    }
}
