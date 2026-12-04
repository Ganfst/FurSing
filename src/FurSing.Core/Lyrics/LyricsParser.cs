using System.Text;
using FurSing.Core.Model;

namespace FurSing.Core.Lyrics;

/// <summary>Convierte el texto de una letra en frases y palabras sin sincronizar.</summary>
public static class LyricsParser
{
    /// <summary>
    /// Cada línea con texto es una frase y una o más líneas en blanco separan estrofas.
    /// Las palabras se separan por espacios y conservan su puntuación.
    /// </summary>
    public static List<LyricLine> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = new List<LyricLine>();
        var startsStanza = true;

        foreach (var rawLine in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var words = SplitWords(rawLine);
            if (words.Count == 0)
            {
                startsStanza = true;
                continue;
            }

            lines.Add(new LyricLine { StartsStanza = startsStanza, Words = words });
            startsStanza = false;
        }

        return lines;
    }

    /// <summary>
    /// Devuelve la letra como texto editable: una frase por línea y una línea en blanco entre estrofas.
    /// <see cref="Parse"/> sobre el resultado da las mismas frases y palabras.
    /// </summary>
    public static string ToText(IEnumerable<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var text = new StringBuilder();
        foreach (var line in lines)
        {
            if (text.Length > 0)
            {
                text.AppendLine();
                if (line.StartsStanza)
                    text.AppendLine();
            }

            text.AppendJoin(' ', line.Words.Select(word => word.Text));
        }

        return text.ToString();
    }

    private static List<LyricWord> SplitWords(string line)
    {
        var words = new List<LyricWord>();

        // Un signo suelto ("-", "♪") no se canta, así que no puede ser una palabra que el usuario
        // tenga que marcar: se une a la palabra anterior o, al inicio de la línea, a la siguiente.
        string? leadingSigns = null;

        foreach (var token in line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (IsSingable(token))
            {
                words.Add(new LyricWord { Text = leadingSigns is null ? token : $"{leadingSigns} {token}" });
                leadingSigns = null;
            }
            else if (words.Count > 0)
            {
                words[^1].Text += $" {token}";
            }
            else
            {
                leadingSigns = leadingSigns is null ? token : $"{leadingSigns} {token}";
            }
        }

        // Una línea hecha solo de signos se conserva como una palabra para no perder texto del usuario.
        if (leadingSigns is not null)
            words.Add(new LyricWord { Text = leadingSigns });

        return words;
    }

    private static bool IsSingable(string token)
    {
        foreach (var rune in token.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
                return true;
        }

        return false;
    }
}
