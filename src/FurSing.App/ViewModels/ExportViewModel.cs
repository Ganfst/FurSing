using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Timing;
using FurSing.Media.Export;
using FurSing.Rendering;

namespace FurSing.App.ViewModels;

/// <summary>El diálogo de exportación a MP4: opciones, progreso y resultado.</summary>
public sealed partial class ExportViewModel : ObservableObject
{
    private readonly KaraokeProject _project;
    private readonly string _audioPath;
    private readonly int _durationMs;
    private readonly string? _projectFilePath;
    private readonly Func<int, int, int, IBackgroundSource?>? _createBackground;
    private readonly Func<int, float>? _audioLevel;
    private readonly IVideoExporter _exporter;
    private readonly IDialogService _dialogs;
    private readonly string _ffmpegPath;
    private readonly string _encoder;
    private readonly Action<ExportSettings> _settingsChosen;
    private readonly Func<IDisposable> _createSleepBlocker;
    private readonly Action<string> _openFolder;

    private readonly object _progressLock = new();
    private string? _defaultVideosFolder;
    private string _outputPath = "";
    private bool _outputChosenByUser;
    private CancellationTokenSource? _cancellation;

    [ObservableProperty]
    private ResolutionOption _selectedResolution;

    [ObservableProperty]
    private int _selectedFps;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsCompleted))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChooseOutputCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFolderCommand))]
    private ExportState _state;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    private double _progress;

    [ObservableProperty]
    private string _resultText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetails))]
    private string _details = "";

    /// <param name="project">Copia propia del proyecto: la exportación no depende de ediciones posteriores.</param>
    /// <param name="audioPath">Audio original que se incrusta en el video.</param>
    /// <param name="durationMs">Duración del audio, en milisegundos.</param>
    /// <param name="projectFilePath">Archivo del proyecto (para proponer un nombre), o <c>null</c>.</param>
    /// <param name="createBackground">
    /// Crea la fuente del fondo para el ancho, el alto y los fotogramas por segundo elegidos, o <c>null</c> si dibuja el
    /// degradado. Se llama al empezar a exportar y la fuente se libera al terminar, fallar o cancelar.
    /// </param>
    /// <param name="audioLevel">Volumen de la canción en cada instante, para el fondo reactivo; <c>null</c> si no lo hay.</param>
    /// <param name="settingsChosen">Se invoca al empezar con la resolución y los fotogramas elegidos.</param>
    /// <param name="createSleepBlocker">Crea el bloqueo de suspensión; por defecto, un <see cref="SleepBlocker"/>.</param>
    /// <param name="openFolder">Abre la carpeta del video; por defecto, el Explorador de Windows.</param>
    public ExportViewModel(
        KaraokeProject project,
        string audioPath,
        int durationMs,
        string? projectFilePath,
        Func<int, int, int, IBackgroundSource?>? createBackground,
        Func<int, float>? audioLevel,
        IVideoExporter exporter,
        IDialogService dialogs,
        string ffmpegPath,
        string encoder,
        Action<ExportSettings>? settingsChosen = null,
        Func<IDisposable>? createSleepBlocker = null,
        Action<string>? openFolder = null)
    {
        _project = project;
        _audioPath = audioPath;
        _durationMs = durationMs;
        _projectFilePath = projectFilePath;
        _createBackground = createBackground;
        _audioLevel = audioLevel;
        _exporter = exporter;
        _dialogs = dialogs;
        _ffmpegPath = ffmpegPath;
        _encoder = encoder;
        _settingsChosen = settingsChosen ?? (static _ => { });
        _createSleepBlocker = createSleepBlocker ?? (static () => new SleepBlocker());
        _openFolder = openFolder ?? OpenInExplorer;

        _selectedResolution = Resolutions.FirstOrDefault(r => r.Width == project.Export.Width && r.Height == project.Export.Height)
                              ?? Resolutions[0];
        _selectedFps = FpsOptions.Contains(project.Export.Fps) ? project.Export.Fps : 30;
    }

    public IReadOnlyList<ResolutionOption> Resolutions { get; } = [new(1920, 1080), new(1280, 720)];

    public IReadOnlyList<int> FpsOptions { get; } = [24, 25, 30, 60];

    /// <summary>Carpeta donde se propone el video (<c>Videos\FurSing</c>). Se crea al exportar.</summary>
    public string? DefaultVideosFolder
    {
        get => _defaultVideosFolder;
        set
        {
            _defaultVideosFolder = value;
            if (!_outputChosenByUser)
                SetOutputPath(ComputeDefaultOutputPath(), chosenByUser: false);
        }
    }

    /// <summary>Ruta completa del MP4 que se generará.</summary>
    public string OutputPath
    {
        get => _outputPath;
        set => SetOutputPath(value ?? "", chosenByUser: true);
    }

    public bool IsRunning => State == ExportState.Running;

    /// <summary>Las opciones se pueden cambiar: no se está exportando.</summary>
    public bool IsIdle => State != ExportState.Running;

    public bool IsCompleted => State == ExportState.Completed;

    public bool IsFailed => State == ExportState.Failed;

    public bool HasDetails => Details.Length > 0;

    public string ProgressText => string.Format(Strings.ExportProgressFormat, (int)Math.Round(Progress * 100));

    /// <summary>Ruta del video terminado, o <c>null</c>.</summary>
    public string? ExportedPath { get; private set; }

    /// <summary>Intenta cerrar el diálogo. Mientras se exporta pregunta si cancelar y devuelve <c>false</c>.</summary>
    public bool ConfirmClose()
    {
        if (!IsRunning)
            return true;

        if (_dialogs.Confirm(Strings.ExportConfirmCancel))
            _cancellation?.Cancel();

        // Mientras se preguntaba, la exportación pudo terminar sola.
        return !IsRunning;
    }

    private bool CanStart => State != ExportState.Running && _outputPath.Trim().Length > 0;

    private bool CanCancel => State == ExportState.Running;

    private bool CanChooseOutput => State != ExportState.Running;

    private bool CanOpenFolder => State == ExportState.Completed;

    [RelayCommand(CanExecute = nameof(CanChooseOutput))]
    private void ChooseOutput()
    {
        var directory = Path.GetDirectoryName(_outputPath);
        var picked = _dialogs.PickVideoDestination(
            string.IsNullOrEmpty(directory) ? null : directory,
            Path.GetFileName(_outputPath));
        if (picked is not null)
            SetOutputPath(picked, chosenByUser: true);
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel() => _cancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(CanOpenFolder))]
    private void OpenFolder()
    {
        if (ExportedPath is { } path)
            _openFolder(path);
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        string outputPath;
        try
        {
            outputPath = Path.GetFullPath(_outputPath.Trim());
            if (string.Equals(outputPath, Path.GetFullPath(_audioPath), StringComparison.OrdinalIgnoreCase))
            {
                State = ExportState.Failed;
                ResultText = Strings.ExportSameAsAudio;
                Details = "";
                return;
            }

            if (!string.Equals(Path.GetExtension(outputPath), ".mp4", StringComparison.OrdinalIgnoreCase))
            {
                outputPath += ".mp4";
                SetOutputPath(outputPath, chosenByUser: true);
            }

            if (Path.GetDirectoryName(outputPath) is { Length: > 0 } directory)
                Directory.CreateDirectory(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            State = ExportState.Failed;
            ResultText = Strings.ExportDestinationFailed;
            Details = ex.Message;
            return;
        }

        var settings = new ExportSettings
        {
            Width = SelectedResolution.Width,
            Height = SelectedResolution.Height,
            Fps = SelectedFps,
        };
        _settingsChosen(settings);

        var request = new VideoExportRequest(
            _ffmpegPath, _audioPath, outputPath,
            settings.Width, settings.Height, settings.Fps, _durationMs,
            _project.Metadata.Title.Trim(), _project.Metadata.Artist.Trim(), _project.Metadata.Album.Trim(),
            _encoder);

        ExportedPath = null;
        Progress = 0;
        ResultText = Strings.ExportRunning;
        Details = "";
        State = ExportState.Running;

        try
        {
            using var cancellation = _cancellation = new CancellationTokenSource();
            using var sleepBlocker = _createSleepBlocker();

            // Se libera después del dibujante: este deja de pedirle fotogramas antes.
            using var background = _createBackground?.Invoke(settings.Width, settings.Height, settings.Fps);
            using var renderer = new FrameRenderer(settings.Width, settings.Height)
            {
                BackgroundSource = background,
                AudioLevel = _audioLevel,
                LanguageHints = _project.Languages,
            };

            // Se crea aquí, en el hilo de la interfaz, para que las notificaciones vuelvan a él.
            var progress = new Progress<double>(value =>
            {
                lock (_progressLock)
                {
                    if (State == ExportState.Running)
                        Progress = Math.Clamp(value, 0, 1);
                }
            });

            void WriteFrame(int index, Span<byte> destination) =>
                renderer.Render(_project, VideoFrames.TimeMs(index, settings.Fps), destination);

            await _exporter.ExportAsync(request, WriteFrame, progress, cancellation.Token);

            ExportedPath = outputPath;
            ResultText = string.Format(Strings.ExportCompleted, Path.GetFileName(outputPath));

            // Con el candado, una notificación de progreso rezagada no pisa el 100 %.
            lock (_progressLock)
            {
                State = ExportState.Completed;
                Progress = 1;
            }
        }
        catch (OperationCanceledException)
        {
            Progress = 0;
            ResultText = Strings.ExportCancelled;
            State = ExportState.Ready;
        }
        catch (VideoExportException ex)
        {
            ResultText = Strings.ExportFailed;
            Details = ex.Details.Length > 0 ? ex.Details : ex.Message;
            State = ExportState.Failed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ResultText = Strings.ExportFailed;
            Details = ex.Message;
            State = ExportState.Failed;
        }
        finally
        {
            _cancellation = null;

            // Si algo inesperado se escapó, el diálogo no puede quedarse «exportando» para siempre.
            if (State == ExportState.Running)
                State = ExportState.Failed;
        }
    }

    private void SetOutputPath(string value, bool chosenByUser)
    {
        _outputChosenByUser = chosenByUser;
        if (_outputPath == value)
            return;

        _outputPath = value;
        OnPropertyChanged(nameof(OutputPath));
        StartCommand.NotifyCanExecuteChanged();
    }

    private string ComputeDefaultOutputPath()
    {
        var folder = !string.IsNullOrEmpty(_defaultVideosFolder)
            ? _defaultVideosFolder
            : Path.GetDirectoryName(_audioPath);
        if (string.IsNullOrEmpty(folder))
            return "";

        var name = GetBaseName();
        var candidate = Path.Combine(folder, name + ".mp4");
        for (var n = 2; File.Exists(candidate); n++)
            candidate = Path.Combine(folder, $"{name} ({n}).mp4");

        return candidate;
    }

    private string GetBaseName()
    {
        var title = _project.Metadata.Title.Trim();
        var artist = _project.Metadata.Artist.Trim();

        var name = title.Length > 0 && artist.Length > 0 ? $"{artist} - {title}"
            : title.Length > 0 ? title
            : _projectFilePath is not null ? Path.GetFileNameWithoutExtension(_projectFilePath)
            : Strings.UntitledProject;

        return FileNames.Sanitize(name, Strings.UntitledProject);
    }

    private static void OpenInExplorer(string path)
    {
        var info = new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false };
        try
        {
            using var process = Process.Start(info);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Abrir la carpeta es una comodidad: si falla, el video ya está exportado.
        }
    }
}
