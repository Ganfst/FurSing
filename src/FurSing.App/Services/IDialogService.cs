using FurSing.App.ViewModels;

namespace FurSing.App.Services;

/// <summary>Diálogos que los viewmodels necesitan abrir, sin depender de ventanas concretas.</summary>
public interface IDialogService
{
    /// <summary>Devuelve la ruta del audio elegido, o <c>null</c> si se canceló.</summary>
    string? PickAudioFile(string? initialDirectory = null, string? title = null);

    /// <summary>Devuelve la ruta de la imagen de fondo elegida (JPG o PNG), o <c>null</c> si se canceló.</summary>
    string? PickImageFile(string? initialDirectory = null);

    /// <summary>Devuelve las rutas de las imágenes elegidas para el pase de fondos (JPG o PNG), en el orden en que se eligieron; vacío si se canceló.</summary>
    IReadOnlyList<string> PickImageFiles(string? initialDirectory = null);

    /// <summary>Devuelve la ruta del video de fondo elegido (mp4, mov, mkv, webm, avi, m4v o cualquier archivo), o <c>null</c> si se canceló.</summary>
    string? PickVideoFile(string? initialDirectory = null);

    /// <summary>Devuelve la ruta del archivo de subtítulos o letra elegido (srt, vtt, ass, ssa, lrc, txt o cualquier archivo), o <c>null</c> si se canceló.</summary>
    string? PickSubtitleFile(string? initialDirectory = null);

    /// <summary>Devuelve la carpeta elegida, o <c>null</c> si se canceló.</summary>
    string? PickFolder(string title);

    /// <summary>Devuelve la ruta del proyecto elegido para abrir, o <c>null</c> si se canceló.</summary>
    string? PickProjectToOpen(string? initialDirectory);

    /// <summary>Devuelve la ruta elegida para guardar el proyecto, o <c>null</c> si se canceló.</summary>
    string? PickProjectToSave(string? initialDirectory, string suggestedName);

    /// <summary>Devuelve la ruta elegida para el video MP4 (pregunta antes de sobrescribir), o <c>null</c> si se canceló.</summary>
    string? PickVideoDestination(string? initialDirectory, string suggestedName);

    /// <summary>Muestra el diálogo de exportación (modal). Vuelve cuando el usuario lo cierra.</summary>
    void ShowExport(ExportViewModel viewModel);

    /// <summary>Muestra la ventana de Ajustes (modal). Vuelve cuando el usuario la cierra.</summary>
    void ShowSettings(SettingsViewModel viewModel);

    /// <summary>
    /// Abre el editor de letra con los idiomas de la canción (el primero es el principal). Con
    /// <paramref name="detectAutomatically"/> el editor puede cambiarlos al detectar el idioma del texto.
    /// Devuelve <c>null</c> si se canceló.
    /// </summary>
    LyricsEditorResult? EditLyrics(string text, IReadOnlyList<string> languageCodes, bool detectAutomatically);

    /// <summary>Pregunta si se guardan los cambios del proyecto antes de continuar.</summary>
    SaveChangesChoice AskSaveChanges(string projectName);

    /// <summary>Pregunta con Sí y No (por defecto, No). Devuelve <c>true</c> si el usuario contesta Sí.</summary>
    bool Confirm(string message);

    void ShowError(string message);
}

/// <param name="LanguageCodes">Idiomas elegidos, el principal primero.</param>
public sealed record LyricsEditorResult(string Text, IReadOnlyList<string> LanguageCodes)
{
    public LyricsEditorResult(string text, string languageCode)
        : this(text, [languageCode])
    {
    }

    /// <summary>El idioma principal.</summary>
    public string LanguageCode => LanguageCodes[0];
}
