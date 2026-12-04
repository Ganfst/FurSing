namespace FurSing.Core.Languages;

/// <summary>Reúne las unidades de toda la letra en el conjunto de idiomas y su confianza.</summary>
internal static class SongAggregator
{
    public static LanguageDetection Aggregate(List<DetectionUnit> units)
    {
        var hard = new Dictionary<string, double>();
        var support = new Dictionary<string, int>();
        var tied = new List<DetectionUnit>();
        double unknown = 0;
        foreach (var u in units)
        {
            if (u.Candidates.Count == 0) unknown += u.Weight;
            else if (u.Candidates.Count == 1)
            {
                var c = u.Candidates[0];
                hard[c] = hard.GetValueOrDefault(c) + u.Weight;
                support[c] = support.GetValueOrDefault(c) + u.Repeats;
            }
            else tied.Add(u);
        }

        // Una frase empatada sigue al idioma con más masa firme en la canción; sin ninguno, gana el primero y cuenta como adivinada.
        var mass = new Dictionary<string, double>(hard);
        double weakMass = 0;
        foreach (var u in tied)
        {
            string? pick = null;
            double best = 0;
            foreach (var c in u.Candidates)
            {
                if (hard.GetValueOrDefault(c) > best) { best = hard[c]; pick = c; }
            }
            if (pick == null) { pick = u.Candidates[0]; weakMass += u.Weight; }
            mass[pick] = mass.GetValueOrDefault(pick) + u.Weight;
            support[pick] = support.GetValueOrDefault(pick) + u.Repeats;
        }

        double total = mass.Values.Sum();
        if (total <= 0 || total / (total + unknown) < LanguageDetectorSettings.MinDecidedFraction) return LanguageDetection.Empty;

        // Con masas iguales se desempata por código para que el resultado sea idéntico en cada ejecución.
        var ranked = mass.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var included = new List<KeyValuePair<string, double>>();
        foreach (var kv in ranked)
        {
            double share = kv.Value / total;
            // El soporte cuenta apariciones: un estribillo en otro idioma repetido dos veces entra con poca parte; una frase suelta, no.
            if (included.Count == 0 || (share >= LanguageDetectorSettings.MinShare && (support[kv.Key] >= 2 || share >= LanguageDetectorSettings.SoloShare)))
                included.Add(kv);
            if (included.Count == LanguageDetectorSettings.MaxLanguages) break;
        }
        double includedMass = included.Sum(kv => kv.Value);
        var shares = included.Select(kv => new LanguageShare(kv.Key, kv.Value / includedMass)).ToList();

        double saturation = Math.Min(1.0, includedMass / LanguageDetectorSettings.SaturationWords);
        double anchored = (total - weakMass) / (total + unknown);
        var kind = shares.Count == 1 ? LanguageDetectionKind.Single : LanguageDetectionKind.Mixed;
        return new LanguageDetection(kind, shares, saturation * anchored);
    }
}
