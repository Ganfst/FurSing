using FurSing.App.Services;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Diálogos falsos: las respuestas se encolan antes de la acción y cada llamada se registra.
/// Un diálogo para el que no queda respuesta hace fallar el test.
/// </summary>
public sealed class FakeDialogService : IDialogService
{
    public Queue<string?> AudioPicks { get; } = new();

    public Queue<string?> ImagePicks { get; } = new();

    public List<string?> ImagePickCalls { get; } = [];

    public Queue<string?> ProjectOpenPicks { get; } = new();

    public Queue<string?> SubtitlePicks { get; } = new();

    public List<string?> SubtitlePickCalls { get; } = [];

    public Queue<string?> ProjectSavePicks { get; } = new();

    public Queue<LyricsEditorResult?> LyricsResults { get; } = new();

    public Queue<SaveChangesChoice> SaveChoices { get; } = new();

    public Queue<bool> Confirmations { get; } = new();

    /// <summary>Se ejecuta cada vez que se pregunta si guardar (por ejemplo, para guardar el archivo a mano).</summary>
    public Action? OnAskSaveChanges { get; set; }

    /// <summary>Se ejecuta al preguntar «¿confirmar?», antes de devolver la respuesta.</summary>
    public Action? OnConfirm { get; set; }

    public List<(string? InitialDirectory, string? Title)> AudioPickCalls { get; } = [];

    public List<string?> OpenPickDirectories { get; } = [];

    public List<(string? InitialDirectory, string SuggestedName)> SavePickCalls { get; } = [];

    public List<string> SaveChangesAsked { get; } = [];

    public List<string> ConfirmMessages { get; } = [];

    public List<string> Errors { get; } = [];

    public int EditLyricsCalls { get; private set; }

    /// <summary>Texto con el que se abrió el editor de letra en cada llamada.</summary>
    public List<string> EditLyricsTexts { get; } = [];

    /// <summary>Idioma con el que se abrió el editor de letra en cada llamada.</summary>
    public List<string> EditLyricsLanguages { get; } = [];

    /// <summary>Lista completa de idiomas con que se abrió el editor de letra en cada llamada.</summary>
    public List<IReadOnlyList<string>> EditLyricsLanguageLists { get; } = [];

    /// <summary>Si el editor se abrió pudiendo cambiar los idiomas al detectarlos, en cada llamada.</summary>
    public List<bool> EditLyricsDetectAutomatically { get; } = [];

    /// <summary>Se ejecuta cada vez que se muestra un error (por ejemplo, para comprobar el estado en ese momento).</summary>
    public Action? OnShowError { get; set; }

    public string? PickAudioFile(string? initialDirectory = null, string? title = null)
    {
        AudioPickCalls.Add((initialDirectory, title));
        return Next(AudioPicks, nameof(PickAudioFile));
    }

    public string? PickImageFile(string? initialDirectory = null)
    {
        ImagePickCalls.Add(initialDirectory);
        return Next(ImagePicks, nameof(PickImageFile));
    }

    public Queue<IReadOnlyList<string>> ImagesPicks { get; } = new();

    public List<string?> ImagesPickCalls { get; } = [];

    public Queue<string?> BackgroundVideoPicks { get; } = new();

    public List<string?> BackgroundVideoPickCalls { get; } = [];

    public IReadOnlyList<string> PickImageFiles(string? initialDirectory = null)
    {
        ImagesPickCalls.Add(initialDirectory);
        return Next(ImagesPicks, nameof(PickImageFiles));
    }

    public string? PickVideoFile(string? initialDirectory = null)
    {
        BackgroundVideoPickCalls.Add(initialDirectory);
        return Next(BackgroundVideoPicks, nameof(PickVideoFile));
    }

    public Queue<string?> FolderPicks { get; } = new();

    public List<string> FolderPickCalls { get; } = [];

    public string? PickFolder(string title)
    {
        FolderPickCalls.Add(title);
        return Next(FolderPicks, nameof(PickFolder));
    }

    public string? PickSubtitleFile(string? initialDirectory = null)
    {
        SubtitlePickCalls.Add(initialDirectory);
        return Next(SubtitlePicks, nameof(PickSubtitleFile));
    }

    public string? PickProjectToOpen(string? initialDirectory)
    {
        OpenPickDirectories.Add(initialDirectory);
        return Next(ProjectOpenPicks, nameof(PickProjectToOpen));
    }

    public string? PickProjectToSave(string? initialDirectory, string suggestedName)
    {
        SavePickCalls.Add((initialDirectory, suggestedName));
        return Next(ProjectSavePicks, nameof(PickProjectToSave));
    }

    public Queue<string?> VideoPicks { get; } = new();

    public List<(string? InitialDirectory, string SuggestedName)> VideoPickCalls { get; } = [];

    /// <summary>Los diálogos de exportación que se habrían mostrado.</summary>
    public List<ExportViewModel> ExportsShown { get; } = [];

    /// <summary>Se ejecuta al «mostrar» el diálogo de exportación (el test puede iniciarla desde aquí).</summary>
    public Action<ExportViewModel>? OnShowExport { get; set; }

    public string? PickVideoDestination(string? initialDirectory, string suggestedName)
    {
        VideoPickCalls.Add((initialDirectory, suggestedName));
        return Next(VideoPicks, nameof(PickVideoDestination));
    }

    public void ShowExport(ExportViewModel viewModel)
    {
        ExportsShown.Add(viewModel);
        OnShowExport?.Invoke(viewModel);
    }

    /// <summary>Las ventanas de Ajustes que se habrían mostrado.</summary>
    public List<SettingsViewModel> SettingsShown { get; } = [];

    /// <summary>Se ejecuta al «mostrar» Ajustes (el test puede cambiar opciones desde aquí).</summary>
    public Action<SettingsViewModel>? OnShowSettings { get; set; }

    public void ShowSettings(SettingsViewModel viewModel)
    {
        SettingsShown.Add(viewModel);
        OnShowSettings?.Invoke(viewModel);
    }

    public LyricsEditorResult? EditLyrics(string text, IReadOnlyList<string> languageCodes, bool detectAutomatically)
    {
        EditLyricsCalls++;
        EditLyricsTexts.Add(text);
        EditLyricsLanguages.Add(languageCodes[0]);
        EditLyricsLanguageLists.Add([.. languageCodes]);
        EditLyricsDetectAutomatically.Add(detectAutomatically);
        return Next(LyricsResults, nameof(EditLyrics));
    }

    public SaveChangesChoice AskSaveChanges(string projectName)
    {
        SaveChangesAsked.Add(projectName);
        OnAskSaveChanges?.Invoke();
        return Next(SaveChoices, nameof(AskSaveChanges));
    }

    public bool Confirm(string message)
    {
        ConfirmMessages.Add(message);
        OnConfirm?.Invoke();
        return Next(Confirmations, nameof(Confirm));
    }

    public void ShowError(string message)
    {
        Errors.Add(message);
        OnShowError?.Invoke();
    }

    private static T Next<T>(Queue<T> answers, string dialog) =>
        answers.Count > 0
            ? answers.Dequeue()
            : throw new Xunit.Sdk.XunitException($"Diálogo inesperado: {dialog}.");
}
