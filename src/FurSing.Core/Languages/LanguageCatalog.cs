namespace FurSing.Core.Languages;

/// <summary>Idiomas que ofrece el selector, en el orden en que se muestran.</summary>
public static class LanguageCatalog
{
    /// <summary>
    /// Español e inglés primero y el resto por su nombre en español. Los dieciséis primeros
    /// pueden salir del detector; los ocho últimos (<c>ca id nl pl ro sv tr vi</c>) solo se eligen a mano.
    /// </summary>
    public static IReadOnlyList<string> Codes { get; } =
    [
        "es", "en", "de", "ar", "ca", "zh", "ko", "fr", "el", "he", "hi", "id",
        "it", "ja", "nl", "pl", "pt", "ro", "ru", "sv", "th", "tr", "uk", "vi",
    ];
}
