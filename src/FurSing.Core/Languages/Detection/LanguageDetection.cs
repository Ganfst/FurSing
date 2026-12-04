namespace FurSing.Core.Languages;

/// <summary>Resultado de detectar el idioma de una letra.</summary>
/// <param name="Kind">Un idioma, varios o ninguno.</param>
/// <param name="Languages">Idiomas de mayor a menor parte; vacía si es <see cref="LanguageDetectionKind.Unknown"/>, uno si es Single y de dos a tres si es Mixed.</param>
/// <param name="Confidence">De 0 a 1; mide cuánto texto hay y qué parte quedó decidida por el propio texto. No es una probabilidad.</param>
public sealed record LanguageDetection(LanguageDetectionKind Kind, IReadOnlyList<LanguageShare> Languages, double Confidence)
{
    /// <summary>Resultado sin idioma, el de un texto vacío o irreconocible.</summary>
    public static LanguageDetection Empty { get; } = new(LanguageDetectionKind.Unknown, [], 0);

    /// <summary>Código del idioma principal, o null si no se detectó ninguno.</summary>
    public string? PrimaryCode => Languages.Count == 0 ? null : Languages[0].Code;
}
