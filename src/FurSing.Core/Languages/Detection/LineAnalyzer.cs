using System.Text;

namespace FurSing.Core.Languages;

/// <summary>Reparte los caracteres de una frase por escritura y crea las unidades de evidencia.</summary>
internal static class LineAnalyzer
{
    private static readonly HashSet<string> RuWords = new(LanguageWordData.RuWords.Split(' '));
    private static readonly HashSet<string> UkWords = new(LanguageWordData.UkWords.Split(' '));

    public static void Analyze(string line, List<DetectionUnit> units)
    {
        int kana = 0, han = 0, hangul = 0, cyrillic = 0, arabic = 0, hebrew = 0, greek = 0, thai = 0, devanagari = 0, zhMarks = 0;
        double ruScore = 0, ukScore = 0;
        var latin = new List<string>();
        var cyrillicToken = new StringBuilder();
        var token = new StringBuilder();
        bool spanishPunctuation = line.Contains('¿') || line.Contains('¡');

        void FlushLatin()
        {
            if (token.Length == 0) return;
            var t = token.ToString().Trim('\'');
            if (t.Length > 0) latin.Add(t);
            token.Clear();
        }

        void FlushCyrillic()
        {
            if (cyrillicToken.Length == 0) return;
            var w = cyrillicToken.ToString();
            cyrillicToken.Clear();
            if (RuWords.Contains(w)) ruScore += 1;
            if (UkWords.Contains(w)) ukScore += 1;
            foreach (var ch in w)
            {
                if ("ыэъё".Contains(ch)) ruScore += 3;
                if ("іїєґ".Contains(ch)) ukScore += 3;
            }
        }

        for (int i = 0; i < line.Length; i++)
        {
            char c = char.ToLowerInvariant(line[i]);
            bool isLatin = char.IsLetter(c) && (c < 0x250 || (c >= 0x1E00 && c <= 0x1EFF));
            if (isLatin) { FlushCyrillic(); token.Append(c); continue; }
            // El apóstrofo dentro de una palabra la mantiene unida (don't, l'amour); al principio o al final se descarta.
            if ((c == '\'' || c == '’') && token.Length > 0 && i + 1 < line.Length && char.IsLetter(line[i + 1])) { token.Append('\''); continue; }
            FlushLatin();
            if (c >= 0x0400 && c <= 0x04FF) { cyrillic++; cyrillicToken.Append(c); continue; }
            FlushCyrillic();
            if ((c >= 0x3040 && c <= 0x30FF) || (c >= 0x31F0 && c <= 0x31FF) || (c >= 0xFF66 && c <= 0xFF9F)) kana++;
            else if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0xF900 && c <= 0xFAFF))
            {
                han++;
                if (LanguageWordData.ZhMarkers.Contains(c)) zhMarks++;
            }
            else if ((c >= 0xAC00 && c <= 0xD7AF) || (c >= 0x1100 && c <= 0x11FF) || (c >= 0x3130 && c <= 0x318F)) hangul++;
            else if (c >= 0x0600 && c <= 0x06FF) arabic++;
            else if (c >= 0x0590 && c <= 0x05FF) hebrew++;
            else if (c >= 0x0370 && c <= 0x03FF) greek++;
            else if (c >= 0x0E00 && c <= 0x0E7F) thai++;
            else if (c >= 0x0900 && c <= 0x097F) devanagari++;
        }
        FlushLatin();
        FlushCyrillic();

        if (kana > 0) units.Add(Hard("ja", (kana + han) / 2.0));
        else if (hangul > 0) units.Add(Hard("ko", hangul / 2.0));
        else if (han > 0)
        {
            var u = new DetectionUnit { Weight = han / 2.0 };
            u.Candidates.Add("zh");
            // Sin marcas propias del chino puede ser japonés sin kana: lo decide el resto de la letra.
            if (zhMarks == 0) u.Candidates.Add("ja");
            units.Add(u);
        }
        if (cyrillic > 0)
        {
            var u = new DetectionUnit { Weight = cyrillic / 4.5 };
            if (ukScore > ruScore) u.Candidates.Add("uk");
            else if (ruScore > ukScore) u.Candidates.Add("ru");
            else { u.Candidates.Add("ru"); u.Candidates.Add("uk"); }
            units.Add(u);
        }
        if (arabic > 0) units.Add(Hard("ar", arabic / 4.5));
        if (hebrew > 0) units.Add(Hard("he", hebrew / 4.0));
        if (greek > 0) units.Add(Hard("el", greek / 5.0));
        if (thai > 0) units.Add(Hard("th", thai / 5.0));
        if (devanagari > 0) units.Add(Hard("hi", devanagari / 4.0));
        if (latin.Count > 0)
        {
            var u = LatinScorer.Score(latin, spanishPunctuation);
            if (u != null) units.Add(u);
        }
    }

    private static DetectionUnit Hard(string code, double weight)
    {
        var u = new DetectionUnit { Weight = Math.Max(weight, 0.5) };
        u.Candidates.Add(code);
        return u;
    }
}
