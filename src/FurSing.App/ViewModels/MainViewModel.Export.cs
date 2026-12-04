using System.ComponentModel;
using System.IO;
using System.Windows.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Timing;
using FurSing.Media.Export;

namespace FurSing.App.ViewModels;

/// <summary>La exportación del video: comprobaciones previas y apertura del diálogo.</summary>
public sealed partial class MainViewModel
{
    private readonly IVideoExporter _videoExporter;
    private readonly Func<string?> _ffmpegLocator;
    private readonly Func<string, CancellationToken, Task<string?>> _encoderChooser;
    private readonly Func<IDisposable>? _sleepBlockerFactory;
    private readonly Action<string>? _openFolder;

    /// <summary>El diálogo de exportación está abierto.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private bool _isExporting;

    /// <summary>Se está generando el video (para el icono de la barra de tareas).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExportTaskbarState))]
    private bool _isExportRunning;

    /// <summary>Estado del indicador de progreso del icono de la barra de tareas.</summary>
    public TaskbarItemProgressState ExportTaskbarState =>
        IsExportRunning ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.None;

    /// <summary>Progreso de la exportación, de 0 a 1 (para el icono de la barra de tareas).</summary>
    [ObservableProperty]
    private double _exportProgress;

    /// <summary>Carpeta donde se proponen los videos (<c>Videos\FurSing</c>). La fija quien crea el viewmodel.</summary>
    public string? DefaultVideosFolder { get; set; }

    private bool CanExport =>
        HasAudio && !IsSyncing && !IsLoadingAudio && !IsExporting
        && _document.Project.Audio is not null
        && LyricsTiming.Count(_document.Project.Lines).SyncedWords > 0;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        if (_ffmpegLocator() is not { } ffmpeg)
        {
            _dialogs.ShowError(Strings.ExportFfmpegMissing);
            return;
        }

        var encoder = await _encoderChooser(ffmpeg, CancellationToken.None);

        // Mientras se comprobaba el codificador pudo cambiar el estado de la sesión.
        if (_disposed || !CanExport)
            return;

        if (encoder is null)
        {
            _dialogs.ShowError(Strings.ExportFfmpegMissing);
            return;
        }

        var unsynced = LyricsTiming.Count(_document.Project.Lines).UnsyncedWords;
        if (unsynced > 0 && !_dialogs.Confirm(string.Format(Strings.ExportUnsyncedWarning, unsynced)))
            return;

        var missingBackground = CurrentMissingBackgroundFiles();
        if (missingBackground.Count > 0
            && !_dialogs.Confirm(string.Format(Strings.ExportBackgroundMissing, string.Join(", ", missingBackground))))
            return;

        if (IsPlaying)
        {
            _player.Pause();
            SetPlaying(false);
        }

        var project = _document.Project;

        // Una copia: la exportación dura minutos y no debe verse afectada por lo que se edite después.
        var copy = ProjectFile.Deserialize(ProjectFile.Serialize(project));
        var viewModel = new ExportViewModel(
            copy,
            project.Audio!.Path,
            project.Audio.DurationMs,
            _document.FilePath,
            (width, height, fps) => _backgroundSources.Create(copy.Style, ffmpeg, width, height, fps, exportMode: true),
            _audioLevel,
            _videoExporter,
            _dialogs,
            ffmpeg,
            encoder,
            ApplyExportSettings,
            _sleepBlockerFactory,
            _openFolder)
        {
            DefaultVideosFolder = DefaultVideosFolder,
        };

        void OnExportChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(ExportViewModel.Progress) or nameof(ExportViewModel.State))
            {
                ExportProgress = viewModel.Progress;
                IsExportRunning = viewModel.IsRunning;
            }
        }

        viewModel.PropertyChanged += OnExportChanged;
        IsExporting = true;
        try
        {
            _dialogs.ShowExport(viewModel);
        }
        finally
        {
            viewModel.PropertyChanged -= OnExportChanged;
            IsExporting = false;
            IsExportRunning = false;
            ExportProgress = 0;
        }

        if (viewModel.ExportedPath is { } exported)
        {
            HasExported = true;
            StatusText = string.Format(Strings.StatusExported, Path.GetFileName(exported));
        }
    }

    /// <summary>Guarda en el proyecto la resolución y los fotogramas elegidos; solo lo ensucia si cambiaron.</summary>
    private void ApplyExportSettings(ExportSettings chosen)
    {
        var current = _document.Project.Export;
        if (current.Width == chosen.Width && current.Height == chosen.Height && current.Fps == chosen.Fps)
            return;

        current.Width = chosen.Width;
        current.Height = chosen.Height;
        current.Fps = chosen.Fps;
        _document.MarkDirty();
    }

    private static string? LocateFfmpeg() =>
        FfmpegLocator.Find(AppContext.BaseDirectory, Environment.GetEnvironmentVariable("PATH"));
}
