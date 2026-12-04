using System.Text;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.Core.Lyrics;

/// <summary>
/// Conserva los tiempos ya sincronizados cuando el usuario edita el texto de la letra. Las palabras se emparejan
/// por clave (ver <see cref="GetWordKey"/>) con prefijo común, sufijo común y un alineamiento del tramo central;
/// solo se heredan tiempos en las frases nuevas en las que el emparejamiento es de fiar.
/// </summary>
public static class LyricsMerge
{
    /// <summary>Límite de celdas <c>(a + 1) * (b + 1)</c> del alineamiento del tramo central; por encima no se alinea.</summary>
    public const int DefaultMaxAlignmentCells = 4_000_000;

    /// <summary>
    /// Clave de comparación de una palabra: se normaliza a FormD, se conservan solo letras y dígitos y se pasa a minúsculas
    /// invariantes. Si no queda nada, la clave es el propio texto. <c>Adiós</c>, <c>adios</c> y <c>¡ADIÓS!</c> comparten clave.
    /// </summary>
    public static string GetWordKey(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var key = new StringBuilder(text.Length);
        foreach (var rune in text.Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
                key.Append(Rune.ToLowerInvariant(rune).ToString());
        }

        return key.Length > 0 ? key.ToString() : text;
    }

    /// <summary>
    /// Devuelve las frases de <paramref name="edited"/> (sin tiempos) con los tiempos de <paramref name="current"/> allí donde
    /// el emparejamiento es seguro. No modifica ninguna de las dos entradas. Si la entrada está en forma normal, el resultado también.
    /// </summary>
    /// <param name="current">Letra actual, con sus tiempos.</param>
    /// <param name="edited">Letra editada, resultado de <see cref="LyricsParser.Parse"/> sobre el texto nuevo.</param>
    /// <param name="options">Duración y tope de fin de frase para recalcular los fines.</param>
    /// <param name="maxAlignmentCells">Límite de celdas del alineamiento del tramo central.</param>
    public static LyricsMergeResult Merge(
        IReadOnlyList<LyricLine> current,
        IReadOnlyList<LyricLine> edited,
        TimingOptions options,
        int maxAlignmentCells = DefaultMaxAlignmentCells)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(edited);
        ArgumentNullException.ThrowIfNull(options);

        // M2: palabras de ambas letras en orden de documento.
        var oldWords = Flatten(current);
        var newWords = Flatten(edited);
        var oldKeys = oldWords.Select(w => GetWordKey(w.Word.Text)).ToArray();
        var newKeys = newWords.Select(w => GetWordKey(w.Word.Text)).ToArray();
        int oldCount = oldWords.Count, newCount = newWords.Count;

        // partner[j] = índice de la palabra antigua emparejada con la nueva j, o -1.
        var partner = new int[newCount];
        var isAnchor = new bool[newCount];
        Array.Fill(partner, -1);

        // M3 (a) y (b): prefijo y sufijo comunes.
        var prefix = 0;
        while (prefix < oldCount && prefix < newCount && oldKeys[prefix] == newKeys[prefix])
            prefix++;

        var suffix = 0;
        var maxSuffix = Math.Min(oldCount, newCount) - prefix;
        while (suffix < maxSuffix && oldKeys[oldCount - 1 - suffix] == newKeys[newCount - 1 - suffix])
            suffix++;

        var anchors = new List<(int Old, int New)>();
        for (var i = 0; i < prefix; i++)
            anchors.Add((i, i));

        // M3 (c): alineamiento del tramo central.
        int middleOld = oldCount - prefix - suffix, middleNew = newCount - prefix - suffix;
        var tooLarge = middleOld > 0 && middleNew > 0 && (long)(middleOld + 1) * (middleNew + 1) > maxAlignmentCells;
        if (middleOld > 0 && middleNew > 0 && !tooLarge)
        {
            foreach (var (i, j) in AlignMiddle(oldKeys, newKeys, prefix, middleOld, middleNew))
                anchors.Add((prefix + i, prefix + j));
        }

        for (var i = 0; i < suffix; i++)
            anchors.Add((oldCount - suffix + i, newCount - suffix + i));

        foreach (var (o, n) in anchors)
        {
            partner[n] = o;
            isAnchor[n] = true;
        }

        // M4: huecos del mismo tamaño entre anclas consecutivas se emparejan posición a posición (sustituciones).
        var previous = (Old: -1, New: -1);
        foreach (var anchor in anchors.Append((Old: oldCount, New: newCount)))
        {
            int oldGap = anchor.Old - previous.Old - 1, newGap = anchor.New - previous.New - 1;
            if (oldGap == newGap && !tooLarge)
            {
                for (var d = 1; d <= oldGap; d++)
                    partner[previous.New + d] = previous.Old + d;
            }

            previous = anchor;
        }

        // M5: confianza por frase nueva.
        var carried = new bool[newCount];
        var lineStart = 0;
        foreach (var line in edited)
        {
            var w = line.Words.Count;
            if (w == 0)
                continue;

            var anchored = 0;
            var allPaired = true;
            for (var t = 0; t < w; t++)
            {
                if (isAnchor[lineStart + t])
                    anchored++;
                if (partner[lineStart + t] < 0)
                    allPaired = false;
            }

            var trusted = 2 * anchored >= w;
            if (!trusted && allPaired && w - anchored <= 2)
                trusted = IsWholeOldLine(current, oldWords, partner, lineStart, w)
                    && AllSubstitutionsAreNearMisses(oldKeys, newKeys, partner, isAnchor, lineStart, w);

            if (trusted)
            {
                for (var t = 0; t < w; t++)
                    carried[lineStart + t] = partner[lineStart + t] >= 0;
            }

            lineStart += w;
        }

        // Resultado: estructura y texto de la letra editada, tiempos de la actual.
        var result = new List<LyricLine>(edited.Count);
        var resultWords = new List<LyricWord>(newCount);
        foreach (var line in edited)
        {
            var copy = new LyricLine { StartsStanza = line.StartsStanza };
            foreach (var word in line.Words)
            {
                var source = carried[resultWords.Count] ? oldWords[partner[resultWords.Count]].Word : null;
                var created = new LyricWord { Text = word.Text, StartMs = source?.StartMs, EndMs = source?.EndMs, Effect = source?.Effect };
                copy.Words.Add(created);
                resultWords.Add(created);
            }

            result.Add(copy);
        }

        // M6: el fin se conserva si la palabra siguiente sigue siendo la misma; si no, se vuelve a derivar.
        for (var j = 0; j < newCount; j++)
        {
            if (!carried[j] || resultWords[j].StartMs is null)
                continue;

            var sameSuccessor = j + 1 < newCount
                ? carried[j + 1] && partner[j + 1] == partner[j] + 1
                : partner[j] == oldCount - 1;

            if (!sameSuccessor)
                resultWords[j].EndMs = LyricsTiming.DeriveEnd(result, new WordRef(newWords[j].Line, newWords[j].IndexInLine), options);
        }

        // M7: recuento.
        var oldSynced = oldWords.Count(w => w.Word.StartMs is not null);
        var preserved = 0;
        for (var j = 0; j < newCount; j++)
        {
            if (carried[j] && oldWords[partner[j]].Word.StartMs is not null)
                preserved++;
        }

        return new LyricsMergeResult(result, preserved, oldSynced - preserved, IsSameText(current, edited));
    }

    // Las parejas de la frase nueva son exactamente una frase antigua completa: consecutivas, desde su primera palabra y del mismo tamaño.
    private static bool IsWholeOldLine(
        IReadOnlyList<LyricLine> current,
        List<(LyricWord Word, int Line, int IndexInLine)> oldWords,
        int[] partner,
        int lineStart,
        int wordCount)
    {
        var first = partner[lineStart];
        if (oldWords[first].IndexInLine != 0 || current[oldWords[first].Line].Words.Count != wordCount)
            return false;

        for (var t = 1; t < wordCount; t++)
        {
            if (partner[lineStart + t] != first + t)
                return false;
        }

        return true;
    }

    // Cada sustitución de la frase es un "casi acierto": distancia de Levenshtein <= 1, o <= 2 con ambas claves de al menos 4 caracteres.
    private static bool AllSubstitutionsAreNearMisses(
        string[] oldKeys,
        string[] newKeys,
        int[] partner,
        bool[] isAnchor,
        int lineStart,
        int wordCount)
    {
        for (var t = 0; t < wordCount; t++)
        {
            var j = lineStart + t;
            if (isAnchor[j])
                continue;

            string a = oldKeys[partner[j]], b = newKeys[j];
            var distance = Levenshtein(a, b);
            var near = distance <= 1 || (distance <= 2 && a.Length >= 4 && b.Length >= 4);
            if (!near)
                return false;
        }

        return true;
    }

    private static int Levenshtein(string a, string b)
    {
        var row = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
            row[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }

        return row[b.Length];
    }

    // Devuelve las anclas (coincidencias exactas de clave) del tramo central, como índices relativos a su inicio.
    private static List<(int Old, int New)> AlignMiddle(string[] oldKeys, string[] newKeys, int offset, int n, int m)
    {
        // Puntuación = coincidencias * peso + diagonales sin coincidencia; el peso supera el máximo de diagonales,
        // así que primero se maximizan las coincidencias y después las diagonales.
        var weight = Math.Min(n, m) + 1;
        var width = m + 1;
        var score = new int[(n + 1) * width];

        for (var i = n - 1; i >= 0; i--)
        {
            for (var j = m - 1; j >= 0; j--)
            {
                var diagonal = score[(i + 1) * width + j + 1] + (oldKeys[offset + i] == newKeys[offset + j] ? weight : 1);
                score[i * width + j] = Math.Max(diagonal, Math.Max(score[(i + 1) * width + j], score[i * width + j + 1]));
            }
        }

        // Recorrido determinista desde el inicio: diagonal si es óptima, si no saltar una antigua, si no una nueva.
        var anchors = new List<(int, int)>();
        int a = 0, b = 0;
        while (a < n && b < m)
        {
            var equal = oldKeys[offset + a] == newKeys[offset + b];
            var here = score[a * width + b];
            if (score[(a + 1) * width + b + 1] + (equal ? weight : 1) == here)
            {
                if (equal)
                    anchors.Add((a, b));
                a++;
                b++;
            }
            else if (score[(a + 1) * width + b] == here)
            {
                a++;
            }
            else
            {
                b++;
            }
        }

        return anchors;
    }

    private static bool IsSameText(IReadOnlyList<LyricLine> a, IReadOnlyList<LyricLine> b)
    {
        if (a.Count != b.Count)
            return false;

        for (var l = 0; l < a.Count; l++)
        {
            if (a[l].StartsStanza != b[l].StartsStanza || a[l].Words.Count != b[l].Words.Count)
                return false;

            for (var w = 0; w < a[l].Words.Count; w++)
            {
                if (!string.Equals(a[l].Words[w].Text, b[l].Words[w].Text, StringComparison.Ordinal))
                    return false;
            }
        }

        return true;
    }

    private static List<(LyricWord Word, int Line, int IndexInLine)> Flatten(IReadOnlyList<LyricLine> lines)
    {
        var words = new List<(LyricWord, int, int)>();
        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
                words.Add((lines[l].Words[w], l, w));
        }

        return words;
    }
}
