using System.IO;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Languages;
using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    private bool CanImportSubtitles => CanEditProject && !IsLoadingAudio;

    [RelayCommand(CanExecute = nameof(CanImportSubtitles))]
    private void ImportSubtitles()
    {
        if (_dialogs.PickSubtitleFile(GetOpenDirectory()) is { } path)
            ImportSubtitleFile(path);
    }

    internal bool ProjectHasLyrics => _document.Project.Lines.Count > 0;

    /// <summary>La pregunta de reemplazar la letra actual; avisa de los tiempos que se perderían.</summary>
    internal bool ConfirmReplaceLyrics()
    {
        var question = LyricsTiming.Count(_document.Project.Lines).SyncedWords > 0
            ? Strings.ConfirmImportSubtitlesTimings
            : Strings.ConfirmImportSubtitles;
        return _dialogs.Confirm(question);
    }

    /// <summary>
    /// Pone una transcripción como la letra del proyecto, por el mismo camino que un archivo de subtítulos importado.
    /// Si el proyecto no tenía letra, sus idiomas pasan a ser el detectado.
    /// </summary>
    internal void ApplyTranscribedLyrics(List<LyricLine> lines, string language)
    {
        var project = _document.Project;
        var hadLyrics = project.Lines.Count > 0;
        project.Lines = lines;
        if (!hadLyrics && !string.IsNullOrWhiteSpace(language))
            project.Languages = [.. LanguageCodes.Normalize([language])];

        _document.MarkDirty();
        RebuildLyricItems();
    }

    private void ImportSubtitleFile(string path)
    {
        var name = Path.GetFileName(path);
        if (!LyricsFiles.TryRead(path, out var text))
        {
            _dialogs.ShowError(string.Format(Strings.LyricsLoadFailed, name));
            return;
        }

        var import = SubtitleReader.Read(text, name);
        if (import.Lines.Count == 0)
        {
            _dialogs.ShowError(string.Format(Strings.ImportSubtitlesUnreadable, name));
            return;
        }

        var project = _document.Project;
        var hadLyrics = project.Lines.Count > 0;
        if (hadLyrics && !ConfirmReplaceLyrics())
            return;

        var options = CreateTimingOptions();
        project.Lines = SubtitleConverter.ToLyricLines(
            import, options.DurationMs > 0 ? options.DurationMs : null, options.PhraseEndCapMs);

        if (!hadLyrics)
        {
            var detection = LanguageDetector.Detect(
                import.Lines.Select(line => string.Join(' ', line.Words.Select(word => word.Text))));
            if (LanguageDetector.Suggest(detection) == LanguageSuggestion.Detected)
                project.Languages = [.. LanguageCodes.Normalize(detection.Languages.Select(language => language.Code))];
        }

        // Cada campo se asigna por su propiedad: así se marca el documento y se actualizan los cuadros.
        if (Title.Length == 0 && !string.IsNullOrWhiteSpace(import.Title))
            Title = import.Title.Trim();
        if (Artist.Length == 0 && !string.IsNullOrWhiteSpace(import.Artist))
            Artist = import.Artist.Trim();
        if (Album.Length == 0 && !string.IsNullOrWhiteSpace(import.Album))
            Album = import.Album.Trim();

        _document.MarkDirty();
        RebuildLyricItems();

        var stats = LyricsTiming.Count(project.Lines);
        StatusText = import.SkippedCues > 0
            ? string.Format(Strings.StatusSubtitlesSkipped, name, project.Lines.Count, stats.SyncedWords, import.SkippedCues)
            : string.Format(Strings.StatusSubtitlesImported, name, project.Lines.Count, stats.SyncedWords);
    }
}
