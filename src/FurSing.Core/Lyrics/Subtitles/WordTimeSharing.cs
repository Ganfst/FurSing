using System.Text;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Reparte un intervalo entre palabras sin tiempos en proporción a sus letras.</summary>
internal static class WordTimeSharing
{
    private const int MinWordMs = 50;

    public static (int Start, int End)[] Share(IReadOnlyList<string> words, int start, int end)
    {
        var count = words.Count;
        var weights = new long[count];
        long sum = 0;
        for (var i = 0; i < count; i++)
        {
            weights[i] = Math.Max(1, Letters(words[i]));
            sum += weights[i];
        }

        long total = end - start;
        long slack = total - (long)MinWordMs * count;

        // El reparto exacto puede dejar palabras de una letra por debajo del mínimo; si cabe, todas
        // reciben el mínimo y solo el resto se reparte en proporción.
        var floor = slack >= 0 && weights.Any(w => total * w / sum < MinWordMs);

        var result = new (int, int)[count];
        long cumulative = 0;
        var from = (long)start;
        for (var i = 0; i < count; i++)
        {
            cumulative += weights[i];
            var to = floor
                ? start + (long)MinWordMs * (i + 1) + slack * cumulative / sum
                : start + total * cumulative / sum;
            result[i] = ((int)from, (int)to);
            from = to;
        }

        return result;
    }

    private static int Letters(string word)
    {
        var letters = 0;
        foreach (var rune in word.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
                letters++;
        }

        return letters;
    }
}
