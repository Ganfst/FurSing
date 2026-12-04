namespace FurSing.Core.Languages;

/// <summary>Puntúa un grupo de palabras latinas con palabras funcionales, tildes y terminaciones típicas de cada idioma.</summary>
internal static class LatinScorer
{
    private const int N = 6; // es en pt fr it de

    private static readonly Dictionary<string, double[]> WordWeights = BuildWordWeights();
    private static readonly HashSet<string> Neutral = new(LanguageWordData.Neutral.Split(' '));

    // Una palabra que está en k listas da 1/k a cada una: "a", "de" y "que" pesan poco, "você" o "the" pesan todo.
    private static Dictionary<string, double[]> BuildWordWeights()
    {
        var sets = new Dictionary<string, List<int>>();
        for (int l = 0; l < N; l++)
        {
            foreach (var w in LanguageWordData.Words[l].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                // Las que terminan en apóstrofo son prefijos de elisión (l', d'); se buscan sin plegar.
                var key = w.EndsWith('\'') ? w : TextFolder.Fold(w);
                if (!sets.TryGetValue(key, out var s)) sets[key] = s = [];
                if (!s.Contains(l)) s.Add(l);
            }
        }
        var d = new Dictionary<string, double[]>();
        foreach (var (key, s) in sets)
        {
            var a = new double[N];
            foreach (var l in s) a[l] = 1.0 / s.Count;
            d[key] = a;
        }
        foreach (var c in LanguageWordData.EnglishContractions.Split(' '))
        {
            var a = new double[N];
            a[1] = 1.5;
            d[c] = a;
        }
        return d;
    }

    /// <summary>Devuelve la unidad de la frase, o null si solo había interjecciones.</summary>
    public static DetectionUnit? Score(List<string> tokens, bool spanishPunctuation)
    {
        var s = new double[N];
        int words = 0;
        if (spanishPunctuation) s[0] += 2;
        var distinct = new HashSet<string>();
        var hits = new int[N];
        foreach (var t in tokens)
        {
            // Una palabra repetida en la frase ("ai ai ai") cuenta una sola vez.
            if (Neutral.Contains(t) || !distinct.Add(t)) continue;
            words++;
            ScoreToken(t, s);
            CountHits(TextFolder.Fold(t), hits);
        }
        if (words == 0) return null;

        var order = Enumerable.Range(0, N).OrderByDescending(i => s[i]).ToArray();
        double top = s[order[0]];
        var unit = new DetectionUnit { Weight = words };
        double coverage = (double)hits[order[0]] / words;
        if (top < LanguageDetectorSettings.MinEvidence || coverage < LanguageDetectorSettings.MinCoverage) return unit;
        foreach (var i in order)
        {
            if (s[i] >= top - LanguageDetectorSettings.Margin && s[i] >= LanguageDetectorSettings.MinEvidence)
                unit.Candidates.Add(LanguageWordData.LatinCodes[i]);
        }
        return unit;
    }

    private static void CountHits(string folded, int[] hits)
    {
        if (WordWeights.TryGetValue(folded, out var ww))
        {
            for (int i = 0; i < N; i++) if (ww[i] > 0) hits[i]++;
        }
        else
        {
            int p = folded.IndexOf('\'');
            if (p < 0) return;
            bool hasPrefix = WordWeights.TryGetValue(folded[..(p + 1)], out var wp);
            bool hasRest = WordWeights.TryGetValue(folded[(p + 1)..], out var wr);
            for (int i = 0; i < N; i++)
                if ((hasPrefix && wp![i] > 0) || (hasRest && wr![i] > 0)) hits[i]++;
        }
    }

    private static void Add(double[] s, double[] w)
    {
        for (int i = 0; i < N; i++) s[i] += w[i];
    }

    private static void ScoreToken(string raw, double[] s)
    {
        var f = TextFolder.Fold(raw);
        if (WordWeights.TryGetValue(f, out var w)) Add(s, w);
        else if (f.Contains('\''))
        {
            // l'amour se lee como l' + amour; las contracciones inglesas desconocidas suman a inglés.
            int p = f.IndexOf('\'');
            var prefix = f[..(p + 1)];
            var rest = f[(p + 1)..];
            if (WordWeights.TryGetValue(prefix, out var wp)) Add(s, wp);
            if (rest.Length > 0 && WordWeights.TryGetValue(rest, out var wr)) Add(s, wr);
            if (f.EndsWith("n't") || f.EndsWith("'re") || f.EndsWith("'ll") || f.EndsWith("'ve") || f.EndsWith("'m") || f.EndsWith("'s") || f.EndsWith("'d")) s[1] += 1.0;
            f = rest;
            raw = raw[(p + 1)..];
        }

        // Los signos se leen en la palabra original porque plegar los borra.
        foreach (var ch in raw)
        {
            switch (ch)
            {
                case 'ñ': s[0] += 2.5; break;
                case 'ã': case 'õ': s[2] += 2.0; break;
                case 'ß': s[5] += 2.0; break;
                case 'ä': case 'ü': s[5] += 1.2; break;
                case 'ö': s[5] += 1.0; break;
                case 'œ': s[3] += 2.0; break;
                case 'ë': case 'ï': s[3] += 1.5; break;
                case 'î': case 'û': s[3] += 1.0; break;
                case 'ò': case 'ì': s[4] += 1.5; break;
                case 'ù': s[3] += 0.7; s[4] += 0.9; break;
                case 'è': s[3] += 1.0; s[4] += 0.8; break;
                case 'ê': s[3] += 1.0; s[2] += 0.8; break;
                case 'ô': case 'â': s[3] += 0.8; s[2] += 0.8; break;
                case 'à': s[3] += 0.6; s[4] += 0.6; s[2] += 0.5; break;
                case 'é': s[3] += 0.6; s[0] += 0.2; s[2] += 0.2; s[4] += 0.2; break;
                case 'ç': s[3] += 1.0; s[2] += 1.0; break;
                case 'í': case 'ó': case 'ú': case 'á': s[0] += 0.6; s[2] += 0.6; break;
            }
        }
        if (f.Length < 4) return;

        if (f.EndsWith("ing") && f.Length >= 5) s[1] += 0.8;
        if (f.Contains("ght")) s[1] += 1.0;
        if (f.Contains("ough")) s[1] += 1.0;
        if (f.StartsWith("th")) s[1] += 0.5;
        if (f.EndsWith("ly") && f.Length >= 5) s[1] += 0.4;
        if (f.EndsWith("ed") && f.Length >= 5) s[1] += 0.3;
        if (f.EndsWith("cion") || f.EndsWith("ciones")) s[0] += 1.2;
        if (f.EndsWith("ando") || f.EndsWith("iendo")) { s[0] += 0.5; s[2] += 0.3; s[4] += 0.3; }
        if (f.EndsWith("dad") || f.EndsWith("dades")) s[0] += 0.7;
        if (f.EndsWith("cao") || f.EndsWith("coes")) s[2] += 1.5;
        if (f.EndsWith("dade") || f.EndsWith("dades")) s[2] += 0.8;
        if (f.Contains("lh")) s[2] += 1.0;
        if (f.Contains("nh")) s[2] += 0.6;
        if (f.EndsWith("zione") || f.EndsWith("zioni")) s[4] += 1.5;
        if (f.Contains("gli")) s[4] += 1.0;
        if (f.Contains("zz")) s[4] += 0.7;
        if (f.EndsWith("mente")) { s[0] += 0.3; s[2] += 0.3; s[4] += 0.3; }
        if (f.EndsWith("tion") || f.EndsWith("tions")) { s[3] += 0.6; s[1] += 0.3; }
        if (f.EndsWith("ment") || f.EndsWith("ments")) { s[3] += 0.5; s[1] += 0.3; }
        if (f.Contains("eau")) s[3] += 1.0;
        if (f.EndsWith("eux") || f.EndsWith("euse")) s[3] += 1.0;
        if (f.Contains("sch")) s[5] += 1.5;
        if (f.EndsWith("ung") || f.EndsWith("ungen")) s[5] += 1.2;
        if (f.EndsWith("keit") || f.EndsWith("heit")) s[5] += 1.5;
        if (f.EndsWith("lich")) s[5] += 1.0;
        if (f.EndsWith("chen") || f.EndsWith("lein")) s[5] += 1.0;
        if (f.Contains("tz") || f.Contains("pf")) s[5] += 0.7;
        if (f.Length >= 6 && f.StartsWith("ge") && (f.EndsWith("t") || f.EndsWith("en"))) s[5] += 0.5;
    }
}
