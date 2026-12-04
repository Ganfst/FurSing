using System.Text;

namespace FurSing.Core.Languages;

/// <summary>
/// Detecta el idioma de una letra con listas de palabras frecuentes y la escritura de cada carácter, sin red ni datos externos.
/// Es una heurística: con menos de unas cuatro palabras responde "no sé" y no separa los idiomas mezclados dentro de una misma frase.
/// </summary>
public static class LanguageDetector
{
    /// <summary>Confianza mínima de <see cref="LanguageSuggestion.Detected"/> (inclusive).</summary>
    public const double DetectedConfidence = 0.40;

    /// <summary>Confianza mínima de <see cref="LanguageSuggestion.Possible"/> (inclusive).</summary>
    public const double PossibleConfidence = 0.15;

    private static readonly char[] LineTerminators = ['\n', '\r', '\u0085', '\u2028', '\u2029'];

    /// <summary>Detecta el idioma de una letra; las frases se separan en cualquier terminador de línea (el texto pegado de algunos editores trae solo CR, NEL o los separadores Unicode).</summary>
    public static LanguageDetection Detect(string? text) =>
        string.IsNullOrEmpty(text) ? LanguageDetection.Empty : Detect(text.Split(LineTerminators, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Detecta el idioma de una letra dada frase por frase; las etiquetas de sección y las repeticiones no suman evidencia.</summary>
    public static LanguageDetection Detect(IEnumerable<string?> lines)
    {
        var units = new List<DetectionUnit>();
        // Para cada frase ya vista, el rango de unidades que creó su primera aparición.
        var seen = new Dictionary<string, (int Start, int End)>();
        foreach (var raw in lines)
        {
            var line = raw?.Trim();
            if (string.IsNullOrEmpty(line) || IsSectionTag(line)) continue;
            var key = DedupeKey(line);
            if (key.Length == 0) continue;
            if (seen.TryGetValue(key, out var range))
            {
                for (int i = range.Start; i < range.End; i++) units[i].Repeats++;
                continue;
            }
            int start = units.Count;
            LineAnalyzer.Analyze(line, units);
            seen[key] = (start, units.Count);
        }
        return SongAggregator.Aggregate(units);
    }

    /// <summary>Qué hacer con una detección: aplicarla, solo sugerirla o no decir nada.</summary>
    public static LanguageSuggestion Suggest(LanguageDetection detection)
    {
        if (detection.Kind == LanguageDetectionKind.Unknown) return LanguageSuggestion.None;
        if (detection.Confidence >= DetectedConfidence) return LanguageSuggestion.Detected;
        return detection.Confidence >= PossibleConfidence ? LanguageSuggestion.Possible : LanguageSuggestion.None;
    }

    // "[Coro]" y "(x2)" marcan la estructura, no son letra.
    private static bool IsSectionTag(string line) =>
        (line[0] == '[' && line[^1] == ']') ||
        (line[0] == '(' && line[^1] == ')' && line.Length < 20 && !line.Contains(' '));

    private static string DedupeKey(string line)
    {
        var sb = new StringBuilder(line.Length);
        foreach (var ch in TextFolder.Fold(line))
            if (char.IsLetter(ch)) sb.Append(ch);
        return sb.ToString();
    }
}
