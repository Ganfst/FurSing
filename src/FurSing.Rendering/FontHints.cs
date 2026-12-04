namespace FurSing.Rendering;

/// <summary>Convierte los idiomas del proyecto en las etiquetas BCP-47 que Skia usa para elegir la tipografía de reserva.</summary>
public static class FontHints
{
    private static readonly string[] CjkCodes = ["ja", "ko", "zh"];

    /// <summary>
    /// El primer idioma entre <c>ja</c>, <c>ko</c> y <c>zh</c> decide la variante regional de los ideogramas. Con
    /// varias etiquetas Skia hace caso a la última, así que esa va al final; <c>zh</c> pasa a <c>zh-CN</c> porque la
    /// etiqueta sin región no elige la fuente china. Las demás conservan su orden.
    /// </summary>
    public static IReadOnlyList<string> For(IReadOnlyList<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);

        var tags = new List<string>(languages.Count);
        string? chosen = null;
        foreach (var language in languages)
        {
            var code = language?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(code))
                continue;

            if (chosen is null && Array.IndexOf(CjkCodes, code) >= 0)
            {
                chosen = code == "zh" ? "zh-CN" : code;
                continue;
            }

            if (!tags.Contains(code) && code != chosen)
                tags.Add(code == "zh" ? "zh-CN" : code);
        }

        if (chosen is not null)
        {
            tags.Remove(chosen);
            tags.Add(chosen);
        }

        return tags;
    }
}
