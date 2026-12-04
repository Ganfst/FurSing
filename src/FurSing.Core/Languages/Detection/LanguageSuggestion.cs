namespace FurSing.Core.Languages;

/// <summary>Qué puede hacer la aplicación con una detección según su confianza.</summary>
public enum LanguageSuggestion
{
    /// <summary>No está seguro: no se propone ningún idioma.</summary>
    None,

    /// <summary>Hay poco texto: solo se sugiere, nunca se aplica solo.</summary>
    Possible,

    /// <summary>Confianza suficiente para aplicarlo si el usuario no tocó el selector.</summary>
    Detected,
}
