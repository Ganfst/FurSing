using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Languages;
using FurSing.Core.Lyrics;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    [ObservableProperty]
    private bool _hasLyrics;

    /// <summary>Las frases y palabras de la letra con su estado visual.</summary>
    public LyricsViewModel Lyrics { get; } = new();

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void EditLyrics()
    {
        var text = LyricsParser.ToText(_document.Project.Lines);
        ShowLyricsEditor(text, detectAutomatically: _document.Project.Lines.Count == 0);
    }

    /// <summary>Los idiomas con que se dibuja la letra, el principal primero.</summary>
    public IReadOnlyList<string> ProjectLanguages => _document.Project.Languages;

    private void OpenLyricsFile(string path)
    {
        if (LyricsFiles.TryRead(path, out var text))
            ShowLyricsEditor(text, detectAutomatically: true);
        else
            _dialogs.ShowError(string.Format(Strings.LyricsLoadFailed, Path.GetFileName(path)));
    }

    /// <summary>
    /// Edita la letra conservando los tiempos de las palabras que siguen siendo las mismas. Si el
    /// cambio hace perder palabras sincronizadas, pregunta; al decir que no, el editor se reabre con
    /// el texto del usuario.
    /// </summary>
    private void ShowLyricsEditor(string text, bool detectAutomatically)
    {
        var project = _document.Project;
        IReadOnlyList<string> languages = project.Languages;
        var options = CreateTimingOptions();

        // Un texto distinto de la letra actual (un .txt abierto o soltado) trae sus propios idiomas.
        detectAutomatically |= text != LyricsParser.ToText(project.Lines);

        while (true)
        {
            if (_dialogs.EditLyrics(text, languages, detectAutomatically) is not { } result)
                return;

            var edited = LyricsParser.Parse(result.Text);
            var merge = LyricsMerge.Merge(project.Lines, edited, options);

            if (merge.LostSyncedWords > 0
                && !_dialogs.Confirm(string.Format(Strings.ConfirmLyricsLoseTimings, merge.LostSyncedWords)))
            {
                text = result.Text;
                languages = result.LanguageCodes;
                detectAutomatically = false;
                continue;
            }

            var changed = false;
            if (!merge.IsUnchanged)
            {
                project.Lines = merge.Lines;
                RebuildLyricItems();
                changed = true;
            }

            var resultLanguages = LanguageCodes.Normalize(result.LanguageCodes);
            if (!LanguageCodes.SameSequence(resultLanguages, project.Languages))
            {
                project.Languages = [.. resultLanguages];
                OnPropertyChanged(nameof(ProjectLanguages));
                changed = true;
            }

            if (changed)
                _document.MarkDirty();

            StatusText = string.Format(
                Strings.StatusLyricsUpdated, LyricsTiming.Count(project.Lines).UnsyncedWords);
            RefreshSyncState();
            return;
        }
    }

    private void RebuildLyricItems()
    {
        Lyrics.Rebuild(_document.Project.Lines);
        HasLyrics = Lyrics.Lines.Count > 0;
        ClearSelectedWord();
        OnPropertyChanged(nameof(ProjectLanguages));
        UpdateHighlight();
        RefreshSyncState();
    }
}
