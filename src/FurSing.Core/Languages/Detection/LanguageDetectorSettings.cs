namespace FurSing.Core.Languages;

/// <summary>Constantes del algoritmo, medidas sobre los corpus de prueba; cambiar una obliga a repetir esa medición.</summary>
internal static class LanguageDetectorSettings
{
    /// <summary>Puntuación mínima del mejor idioma para que una frase latina cuente.</summary>
    public const double MinEvidence = 1.0;

    /// <summary>Distancia al mejor por debajo de la cual un idioma queda empatado con él.</summary>
    public const double Margin = 0.75;

    /// <summary>Parte mínima para que un idioma secundario entre en el resultado.</summary>
    public const double MinShare = 0.15;

    /// <summary>Parte con la que un idioma secundario entra aunque aparezca una sola vez.</summary>
    public const double SoloShare = 0.30;

    public const int MaxLanguages = 3;

    /// <summary>Fracción de palabras que debe conocer el ganador; protege de idiomas que no están en las listas.</summary>
    public const double MinCoverage = 0.30;

    /// <summary>Fracción mínima de la letra que debe quedar decidida para responder algo.</summary>
    public const double MinDecidedFraction = 0.35;

    /// <summary>Palabras de evidencia a partir de las cuales la confianza ya no crece.</summary>
    public const double SaturationWords = 8.0;
}
