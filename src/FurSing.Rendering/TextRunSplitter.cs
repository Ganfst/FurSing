using System.Globalization;
using System.Text;

namespace FurSing.Rendering;

/// <summary>
/// Reparte el texto de una palabra en tramos que se dibujan con una sola tipografía. Es puro: no toca Skia, la
/// tipografía de cada carácter la da una función.
/// </summary>
public static class TextRunSplitter
{
    /// <summary>
    /// Reparte <paramref name="text"/> por grupos de caracteres (un grupo nunca se parte entre tipografías).
    /// </summary>
    /// <param name="faceOf">Tipografía que dibuja un punto de código: 0 la principal, k &gt; 0 una de reserva, -1 ninguna (se dibuja el cuadro de la principal).</param>
    /// <param name="isColorFace">Indica si una tipografía tiene glifos de color.</param>
    public static IReadOnlyList<TextRun> Split(string text, Func<int, int> faceOf, Func<int, bool> isColorFace)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(faceOf);
        ArgumentNullException.ThrowIfNull(isColorFace);

        if (text.Length == 0)
            return [];

        text = DropLoneSurrogates(text);
        if (text.Length == 0)
            return [];

        if (!IsAscii(text) && !text.IsNormalized(NormalizationForm.FormC))
            text = text.Normalize(NormalizationForm.FormC);

        if (!isColorFace(0) && AllPrimaryAndClean(text, faceOf))
            return [new TextRun(text, 0, false)];

        var runs = new List<TextRun>();
        var pending = new StringBuilder();
        var pendingFace = 0;

        void Flush()
        {
            if (pending.Length == 0)
                return;
            runs.Add(new TextRun(pending.ToString(), pendingFace, false));
            pending.Clear();
        }

        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var runes = new List<Rune>();
            foreach (var rune in ((string)elements.Current).EnumerateRunes())
            {
                if (!IsInvisible(rune.Value))
                    runes.Add(rune);
            }

            if (runes.Count == 0)
                continue;

            var baseIndex = runes.FindIndex(r => !IsMark(r));
            if (baseIndex < 0)
                baseIndex = 0;
            var baseRune = runes[baseIndex];
            var face = Math.Max(0, faceOf(baseRune.Value));

            if (isColorFace(face))
            {
                // Sin composición de glifos, las secuencias de emoji (tonos, familias, teclas) se verían como piezas sueltas.
                Flush();
                runs.Add(new TextRun(baseRune.ToString(), face, true));
                continue;
            }

            if (pending.Length > 0 && pendingFace != face)
                Flush();
            pendingFace = face;

            for (var i = 0; i < runes.Count; i++)
            {
                var rune = runes[i];
                if (i != baseIndex && (IsLeftoverCombining(rune.Value) || faceOf(rune.Value) != face))
                    continue;
                pending.Append(rune.ToString());
            }
        }

        Flush();
        return runs;
    }

    private static bool AllPrimaryAndClean(string text, Func<int, int> faceOf)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (IsInvisible(rune.Value) || IsLeftoverCombining(rune.Value) || faceOf(rune.Value) != 0)
                return false;
        }

        return true;
    }

    private static string DropLoneSurrogates(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                sb.Append(c).Append(text[++i]);
                continue;
            }

            if (!char.IsSurrogate(c))
                sb.Append(c);
        }

        return sb.Length == text.Length ? text : sb.ToString();
    }

    private static bool IsAscii(string text)
    {
        foreach (var c in text)
        {
            if (c > 0x7F)
                return false;
        }

        return true;
    }

    private static bool IsMark(Rune rune)
    {
        var category = Rune.GetUnicodeCategory(rune);
        return category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;
    }

    private static bool IsLeftoverCombining(int cp) => cp is >= 0x0300 and <= 0x036F;

    // Sin composición de glifos estos caracteres dejan un cuadro o un avance de más.
    private static bool IsInvisible(int cp) =>
        cp is 0x200B or 0x200C or 0x200D or 0x2060 or 0xFEFF
            or (>= 0xFE00 and <= 0xFE0F)
            or (>= 0xE0100 and <= 0xE01EF)
            or (>= 0xE0020 and <= 0xE007F)
            or (>= 0x1F3FB and <= 0x1F3FF);
}
