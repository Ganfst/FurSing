using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Settings;
using FurSing.Core.Transcription;
using FurSing.Media;
using FurSing.Media.Export;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromMilliseconds(50);

    private readonly IDialogService _dialogs;
    private readonly IAudioPlayer _player;
    private readonly DispatcherTimer _positionTimer;
    private readonly ProjectDocument _document = new();
    private readonly AppSettings _settings;
    private readonly string _settingsFilePath;

    private CancellationTokenSource? _audioLoad;
    private bool _isScrubbing;
    private bool _isReadingPlayerPosition;
    private bool _disposed;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TogglePlaybackCommand))]
    [NotifyPropertyChangedFor(nameof(CanSeek))]
    private bool _hasAudio;

    [ObservableProperty]
    private bool _isLoadingAudio;

    [ObservableProperty]
    private int _latencyCompensationMs;

    [ObservableProperty]
    private int _phraseEndCapMs;

    [ObservableProperty]
    private string _audioFileName = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    private double _durationSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    private double _positionSeconds;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private string _statusText = Strings.StatusReady;

    // Lo activa la sincronización. Mientras es true no se puede abrir, guardar ni cambiar el proyecto.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NewCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenRecentCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveAsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChooseAudioCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditLyricsCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportSubtitlesCommand))]
    [NotifyCanExecuteChangedFor(nameof(TogglePlaybackCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartSyncCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearSyncCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearSyncFromPositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChooseBackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearBackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddBackgroundImagesCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveBackgroundImageCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveBackgroundImageUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveBackgroundImageDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearBackgroundImagesCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChooseBackgroundVideoCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearBackgroundVideoCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectModuleCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(IsNotSyncing))]
    [NotifyPropertyChangedFor(nameof(CanSeek))]
    private bool _isSyncing;

    /// <param name="dialogs">Diálogos de la aplicación.</param>
    /// <param name="player">Reproductor. El viewmodel lo libera al terminar.</param>
    /// <param name="settingsFilePath">Archivo de ajustes; si no existe se usan los valores por defecto.</param>
    /// <param name="videoExporter">Exportador de video; por defecto, el que usa FFmpeg.</param>
    /// <param name="ffmpegLocator">Devuelve la ruta de ffmpeg.exe o <c>null</c>; por defecto, busca junto a la app y en el PATH.</param>
    /// <param name="encoderChooser">Elige el codificador H.264 de esa instalación de ffmpeg; por defecto, lo pregunta a ffmpeg.</param>
    /// <param name="sleepBlockerFactory">Crea el bloqueo de suspensión de la exportación; por defecto, el real.</param>
    /// <param name="openFolder">Abre la carpeta de un video exportado; por defecto, el Explorador.</param>
    /// <param name="backgroundSources">Crea la fuente del fondo (imágenes o video); por defecto, la real.</param>
    /// <param name="shellIntegration">Publica los proyectos recientes en Windows; por defecto, no hace nada.</param>
    /// <param name="appearance">Aplica el tema y el icono a las ventanas; por defecto, no hace nada.</param>
    /// <param name="transcriptionEngine">Motor de la transcripción automática; por defecto, uno sin programa que siempre falla.</param>
    /// <param name="transcriptionSetup">Lo instalado para transcribir; por defecto, nada.</param>
    /// <param name="openTranscriptionFolder">Abre una carpeta; por defecto, el Explorador.</param>
    /// <param name="transcriptionClock">Reloj en milisegundos para el tiempo transcurrido; por defecto, el del sistema.</param>
    /// <param name="audioDuration">Duración de un audio en milisegundos sin cargarlo en el reproductor, o <c>null</c>; por defecto, la lectura real.</param>
    public MainViewModel(
        IDialogService dialogs,
        IAudioPlayer player,
        string settingsFilePath,
        IVideoExporter? videoExporter = null,
        Func<string?>? ffmpegLocator = null,
        Func<string, CancellationToken, Task<string?>>? encoderChooser = null,
        Func<IDisposable>? sleepBlockerFactory = null,
        Action<string>? openFolder = null,
        IShellIntegration? shellIntegration = null,
        IAppearance? appearance = null,
        IBackgroundSourceFactory? backgroundSources = null,
        ITranscriptionEngine? transcriptionEngine = null,
        ITranscriptionSetup? transcriptionSetup = null,
        Action<string>? openTranscriptionFolder = null,
        Func<long>? transcriptionClock = null,
        Func<string, int?>? audioDuration = null)
    {
        _backgroundSources = backgroundSources ?? new BackgroundSourceFactory();
        _videoExporter = videoExporter ?? new FfmpegVideoExporter();
        _ffmpegLocator = ffmpegLocator ?? LocateFfmpeg;
        _encoderChooser = encoderChooser ?? FfmpegLocator.ChooseVideoEncoderAsync;
        _sleepBlockerFactory = sleepBlockerFactory;
        _openFolder = openFolder;
        _dialogs = dialogs;
        _player = player;
        _settingsFilePath = settingsFilePath;
        _settings = AppSettingsStore.Load(settingsFilePath);
        _persisted = CloneSettings(_settings);
        _shell = shellIntegration ?? new NullShellIntegration();
        _appearance = appearance ?? new NullAppearance();
        Transcription = new TranscriptionViewModel(
            this,
            transcriptionEngine ?? new NullTranscriptionEngine(),
            transcriptionSetup ?? new NullTranscriptionSetup(),
            dialogs,
            openTranscriptionFolder ?? OpenFolderInExplorer,
            transcriptionClock ?? (() => Environment.TickCount64),
            audioDuration ?? AudioDuration.TryRead,
            TranscriptionQualityIds.FromId(_settings.TranscriptionQuality));

        // Se asignan los campos y no las propiedades: cargar los ajustes no debe volver a guardarlos.
        _latencyCompensationMs = _settings.LatencyCompensationMs;
        _phraseEndCapMs = _settings.PhraseEndCapMs;
        _hintsEnabled = _settings.HintsEnabled;
        _guideSeenPersisted = _settings.GuideSeen;
        _previewQuality = FromId(_settings.PreviewQuality);
        _previewFps = _settings.PreviewFps;
        InitializePreview();

        _player.PlaybackEnded += OnPlaybackEnded;
        _player.PlaybackFailed += OnPlaybackFailed;

        _document.Changed += (_, _) =>
        {
            IsWelcomeVisible = false;
            OnPropertyChanged(nameof(WindowTitle));

            // Nuevo y Abrir cambian el proyecto entero: la línea de tiempo tiene que soltar las frases del anterior.
            OnPropertyChanged(nameof(TimelineLines));
        };

        // Todo lo que cambia los tiempos acaba recalculando los estados de la letra.
        Lyrics.Refreshed += (_, _) =>
        {
            OnPropertyChanged(nameof(TimelineLines));
            TimingVersion++;
        };

        _positionTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = PositionRefreshInterval };
        _positionTimer.Tick += (_, _) => OnTick();

        RefreshSyncState();
        ApplyStyle(_document.Project.Style);
        SelectCurrentModule();

        ShowRecent(_settings.RecentProjects, force: true);

        // Los ajustes guardados mandan desde el primer momento, antes de que se muestre ninguna ventana.
        _appearance.ApplyTheme(_settings.Theme);
        _appearance.ApplyIcon(_settings.AppIcon);
    }

    /// <summary>Carpeta donde se proponen los proyectos nuevos (<c>Documentos\FurSing</c>). La fija quien crea el viewmodel.</summary>
    public string? DefaultProjectsFolder { get; set; }

    /// <summary>Título de la ventana: <c>*</c> si hay cambios sin guardar, el nombre del proyecto y la aplicación.</summary>
    public string WindowTitle =>
        string.Format(Strings.WindowTitleFormat, _document.IsDirty ? "*" : "", ProjectName);

    internal ProjectDocument Document => _document;

    private bool CanEditProject => !IsSyncing;

    /// <summary>Lo contrario de <see cref="IsSyncing"/>: habilita los controles que se bloquean al sincronizar.</summary>
    public bool IsNotSyncing => !IsSyncing;

    /// <summary>La barra de posición se puede mover: hay audio y no se está sincronizando.</summary>
    public bool CanSeek => HasAudio && !IsSyncing;

    private string ProjectName => _document.FilePath is { } path
        ? Path.GetFileNameWithoutExtension(path)
        : Strings.UntitledProject;

    public void Dispose()
    {
        _disposed = true;
        Transcription.Dispose();
        _audioLoad?.Cancel();
        _positionTimer.Stop();
        _autosaveTimer?.Stop();
        _player.Dispose();
        _previewSource?.Dispose();
        _previewSource = null;
    }
}
