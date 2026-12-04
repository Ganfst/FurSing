using System.IO;
using System.Windows;
using FurSing.App.Resources;
using FurSing.App.ViewModels;
using FurSing.App.Views;
using FurSing.Core.Persistence;
using FurSing.Media;
using Microsoft.Win32;

namespace FurSing.App.Services;

public sealed class DialogService(Window owner) : IDialogService
{
    private static string ProjectFilter => $"{Strings.ProjectFilesFilterName}|*{ProjectFile.Extension}";

    public string? PickAudioFile(string? initialDirectory = null, string? title = null)
    {
        var patterns = string.Join(';', AudioFormats.Extensions.Select(extension => $"*{extension}"));
        var dialog = new OpenFileDialog
        {
            Title = title ?? Strings.ChooseAudioDialogTitle,
            Filter = $"{Strings.AudioFilesFilterName}|{patterns}",
        };
        if (initialDirectory is not null)
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickImageFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ChooseBackgroundDialogTitle,
            Filter = $"{Strings.ImageFilesFilterName}|*.jpg;*.jpeg;*.png",
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public IReadOnlyList<string> PickImageFiles(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ChooseBackgroundImagesDialogTitle,
            Filter = $"{Strings.ImageFilesFilterName}|*.jpg;*.jpeg;*.png",
            Multiselect = true,
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileNames : [];
    }

    public string? PickVideoFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ChooseBackgroundVideoDialogTitle,
            Filter = $"{Strings.BackgroundVideoFilesFilterName}|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v|{Strings.AllFilesFilterName}|*.*",
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
    }

    public string? PickSubtitleFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ImportSubtitlesDialogTitle,
            Filter = $"{Strings.SubtitleFilesFilterName}|*.srt;*.vtt;*.ass;*.ssa;*.lrc;*.txt|{Strings.AllFilesFilterName}|*.*",
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickProjectToOpen(string? initialDirectory)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.OpenProjectDialogTitle,
            Filter = ProjectFilter,
            DefaultExt = ProjectFile.Extension,
        };
        if (initialDirectory is not null)
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickProjectToSave(string? initialDirectory, string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.SaveProjectDialogTitle,
            Filter = ProjectFilter,
            DefaultExt = ProjectFile.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            FileName = suggestedName,
        };
        if (initialDirectory is not null)
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickVideoDestination(string? initialDirectory, string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.ExportSaveDialogTitle,
            Filter = $"{Strings.VideoFilesFilterName}|*.mp4",
            DefaultExt = ".mp4",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = suggestedName,
        };
        if (!string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.InitialDirectory = initialDirectory;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public void ShowExport(ExportViewModel viewModel)
    {
        var window = new ExportWindow { Owner = owner, DataContext = viewModel };
        window.ShowDialog();
    }

    public void ShowSettings(SettingsViewModel viewModel)
    {
        var window = new SettingsWindow { Owner = owner, DataContext = viewModel };
        window.ShowDialog();
    }

    public LyricsEditorResult? EditLyrics(string text, IReadOnlyList<string> languageCodes, bool detectAutomatically)
    {
        var viewModel = new LyricsEditorViewModel(text, languageCodes, detectAutomatically);
        var window = new LyricsEditorWindow { Owner = owner, DataContext = viewModel };

        return window.ShowDialog() == true
            ? new LyricsEditorResult(viewModel.Text, viewModel.SelectedCodes)
            : null;
    }

    public SaveChangesChoice AskSaveChanges(string projectName)
    {
        var answer = MessageBox.Show(
            owner,
            string.Format(Strings.SaveChangesPrompt, projectName),
            Strings.AppName,
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Yes);

        return answer switch
        {
            MessageBoxResult.Yes => SaveChangesChoice.Save,
            MessageBoxResult.No => SaveChangesChoice.DontSave,
            _ => SaveChangesChoice.Cancel,
        };
    }

    public bool Confirm(string message) =>
        MessageBox.Show(owner, message, Strings.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    public void ShowError(string message) =>
        MessageBox.Show(owner, message, Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
}
