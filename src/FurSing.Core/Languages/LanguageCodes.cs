namespace FurSing.Core.Languages;

/// <summary>Reglas de los códigos de idioma de un proyecto (ISO 639-1 en minúsculas).</summary>
public static class LanguageCodes
{
    /// <summary>Máximo de idiomas de una canción.</summary>
    public const int MaxLanguages = 3;

    /// <summary>Idioma por defecto cuando no queda ningún código válido.</summary>
    public const string Default = "es";

    /// <summary>
    /// Deja una lista válida: códigos de 2 o 3 letras ASCII en minúsculas, sin repetidos (gana la
    /// primera aparición), como mucho <see cref="MaxLanguages"/> y nunca vacía. Repara en lugar de rechazar.
    /// </summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string?>? codes)
    {
        var result = new List<string>();
        if (codes is not null)
        {
            foreach (var code in codes)
            {
                var clean = LanguagePart(code);
                if (clean is null || !IsValidShape(clean) || result.Contains(clean))
                    continue;

                result.Add(clean);
                if (result.Count == MaxLanguages)
                    break;
            }
        }

        if (result.Count == 0)
            result.Add(Default);

        return result;
    }

    /// <summary>Indica si ambas listas tienen los mismos códigos, sin importar el orden.</summary>
    public static bool SameSet(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.ToHashSet(StringComparer.Ordinal).SetEquals(b);
    }

    /// <summary>Indica si ambas listas son iguales y en el mismo orden (el primero es el idioma principal).</summary>
    public static bool SameSequence(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.SequenceEqual(b, StringComparer.Ordinal);
    }

    // Un proyecto viejo o editado a mano puede traer "pt-BR" o "zh_Hant": se conserva solo el idioma.
    private static string? LanguagePart(string? code)
    {
        var trimmed = code?.Trim();
        if (trimmed is null)
            return null;

        var cut = trimmed.IndexOfAny(['-', '_']);
        return (cut < 0 ? trimmed : trimmed[..cut]).ToLowerInvariant();
    }

    private static bool IsValidShape(string code) =>
        code.Length is 2 or 3 && code.All(c => c is >= 'a' and <= 'z');
}
