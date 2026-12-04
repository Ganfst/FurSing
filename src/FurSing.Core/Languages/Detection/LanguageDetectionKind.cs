namespace FurSing.Core.Languages;

/// <summary>Cuántos idiomas encontró el detector en una letra.</summary>
public enum LanguageDetectionKind
{
    /// <summary>No hay texto suficiente o reconocible para decidir.</summary>
    Unknown = 0,

    /// <summary>Un solo idioma.</summary>
    Single = 1,

    /// <summary>Dos o tres idiomas.</summary>
    Mixed = 2,
}
