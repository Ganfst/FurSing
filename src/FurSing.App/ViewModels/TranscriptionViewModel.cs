using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Languages;
using FurSing.Core.Model;
using FurSing.Core.Settings;
using FurSing.Core.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>
/// La transcripción automática de la letra: de la canción abierta o de todas las de una carpeta, en segundo plano.
/// Lo reconocido es un borrador: pasa por el mismo camino que un archivo de subtítulos importado.
/// </summary>
public sealed partial class TranscriptionViewModel : ObservableObject, IDisposable
{
    /// <summary>Valor de <see cref="Language"/> que deja que el programa detecte el idioma.</summary>
    public const string AutoLanguage = "auto";

    private static readonly TimeSpan ElapsedRefreshInterval = TimeSpan.FromSeconds(1);

    private readonly MainViewModel _main;
    private readonly ITranscriptionEngine _engine;
    private readonly ITranscriptionSetup _setup;
    private readonly IDialogService _dialogs;
    private readonly Action<string> _openFolder;
    private readonly Func<long> _clock;
    private readonly Func<string, int?> _audioDuration;
    private readonly DispatcherTimer _elapsedTimer;

    // Protege el reparto del motor entre «Esta canción» y la cola de la carpeta, y la cola misma: en la aplicación
    // todo corre en el hilo de la interfaz, pero las continuaciones de las pruebas no.
    private readonly object _sync = new();
    private readonly SemaphoreSlim _engineGate = new(1, 1);

    private CancellationTokenSource? _workCancellation;
    private CancellationTokenSource? _batchCancellation;
    private TaskCompletionSource? _songTurn;
    private (string Path, int DurationMs)? _workAudio;
    private bool _songChanged;
    private bool _batchLoopRunning;
    private bool _adoptingQuality;
    private PendingResult? _pending;
    private TranscriptionQuality? _songQuality;
    private TranscriptionQuality? _downloadQuality;
    private string? _batchFolder;
    private int _batchQueued;
    private int _batchFinished;

    // La fase de la canción actual, para recomponer el texto con el tiempo transcurrido.
    private TranscriptionStage? _stage;
    private double _stageFraction;
    private long _recognitionStartedAt;

    /// <summary>Nivel elegido; se recuerda en los ajustes.</summary>
    [ObservableProperty]
    private TranscriptionQuality _quality;

    /// <summary>Idioma de la canción: <c>auto</c> o un código del catálogo. No se recuerda.</summary>
    [ObservableProperty]
    private string _language = AutoLanguage;

    /// <summary>Se descarga algo o se reconoce la canción abierta.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TranscribeSongCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranscribeFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isWorking;

    [ObservableProperty]
    private bool _isProgressKnown;

    /// <summary>De 0 a 1.</summary>
    [ObservableProperty]
    private double _progress;

    /// <summary>Una línea con lo que pasa; vacía si no hay nada en marcha.</summary>
    [ObservableProperty]
    private string _statusText = "";

    /// <summary>Lo que dejó el programa del fallo de la última transcripción, para quien quiera verlo.</summary>
    [ObservableProperty]
    private string _errorDetails = "";

    [ObservableProperty]
    private bool _isDownloading;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyPendingCommand))]
    [NotifyCanExecuteChangedFor(nameof(DiscardPendingCommand))]
    private bool _hasPendingResult;

    [ObservableProperty]
    private string _pendingSummary = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenBatchFolderCommand))]
    private bool _hasBatch;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelBatchCommand))]
    private bool _isBatchRunning;

    [ObservableProperty]
    private string _batchSummary = "";

    /// <summary>El texto corto de la barra de estado; vacío si no hay nada de la transcripción en marcha.</summary>
    [ObservableProperty]
    private string _statusBarText = "";

    internal TranscriptionViewModel(
        MainViewModel main,
        ITranscriptionEngine engine,
        ITranscriptionSetup setup,
        IDialogService dialogs,
        Action<string> openFolder,
        Func<long> clock,
        Func<string, int?> audioDuration,
        TranscriptionQuality quality)
    {
        _main = main;
        _engine = engine;
        _setup = setup;
        _dialogs = dialogs;
        _openFolder = openFolder;
        _clock = clock;
        _audioDuration = audioDuration;
        _quality = quality;

        Qualities =
        [
            new(TranscriptionQuality.Fast, Strings.TranscribeFast),
            new(TranscriptionQuality.Medium, Strings.TranscribeBalanced),
            new(TranscriptionQuality.Faithful, Strings.TranscribePrecise),
        ];
        Languages =
        [
            new(AutoLanguage, Strings.TranscribeLanguageAuto),
            .. LanguageCatalog.Codes.Select(code => new ChoiceOption<string>(code, LanguageNames.NameOf(code))),
        ];

        _elapsedTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = ElapsedRefreshInterval };
        _elapsedTimer.Tick += (_, _) => Tick();

        _main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.IsSyncing) or nameof(MainViewModel.HasAudio)
                or nameof(MainViewModel.IsLoadingAudio))
            {
                TranscribeSongCommand.NotifyCanExecuteChanged();
                TranscribeFolderCommand.NotifyCanExecuteChanged();
                ApplyPendingCommand.NotifyCanExecuteChanged();
            }
        };
    }

    public IReadOnlyList<ChoiceOption<TranscriptionQuality>> Qualities { get; }

    public IReadOnlyList<ChoiceOption<string>> Languages { get; }

    /// <summary>Las canciones de la carpeta, con su estado.</summary>
    public ObservableCollection<TranscriptionBatchItem> BatchItems { get; } = [];

    /// <summary>Cambió lo instalado (se descargó o se borró algo): Ajustes vuelve a leerlo.</summary>
    internal event EventHandler? InstallationChanged;

    internal ITranscriptionSetup Setup => _setup;

    /// <summary>Hay una descarga, un reconocimiento o una carpeta en marcha.</summary>
    internal bool IsAnythingRunning => IsWorking || IsBatchRunning;

    /// <summary>Mientras corre la sincronización los comandos esperan; la transcripción en marcha sigue.</summary>
    private bool CanStart => !_main.IsSyncing;

    private bool CanTranscribeSong =>
        CanStart && _main.HasAudio && !_main.IsLoadingAudio && !IsWorking && _main.Document.Project.Audio is not null;

    partial void OnQualityChanged(TranscriptionQuality value)
    {
        if (!_adoptingQuality)
            _main.ChangeTranscriptionQuality(TranscriptionQualityIds.ToId(value));
    }

    /// <summary>Toma el nivel que otra ventana guardó, sin volver a escribirlo.</summary>
    internal void AdoptQuality(TranscriptionQuality value)
    {
        _adoptingQuality = true;
        try
        {
            Quality = value;
        }
        finally
        {
            _adoptingQuality = false;
        }
    }

    partial void OnIsWorkingChanged(bool value)
    {
        RefreshBar();
        if (!value)
            StopTimerIfIdle();
    }

    partial void OnIsBatchRunningChanged(bool value)
    {
        RefreshBar();
        if (!value)
            StopTimerIfIdle();
    }

    partial void OnProgressChanged(double value) => RefreshBar();

    partial void OnIsDownloadingChanged(bool value) => RefreshBar();

    [RelayCommand(CanExecute = nameof(IsWorking))]
    private void Cancel() => _workCancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(IsBatchRunning))]
    private void CancelBatch() => _batchCancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(HasBatch))]
    private void OpenBatchFolder()
    {
        if (_batchFolder is { } folder)
            _openFolder(folder);
    }

    /// <summary>Abre la carpeta donde viven el programa y los modelos.</summary>
    internal void OpenSetupFolder()
    {
        var folder = _setup.Folder;
        if (folder.Length == 0)
            return;

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Sin la carpeta el Explorador abre otra cosa: mejor no abrir nada.
            return;
        }

        _openFolder(folder);
    }

    /// <summary>Hay una descarga o un reconocimiento que usa el modelo de este nivel, o canciones por hacer con él.</summary>
    internal bool IsModelInUse(TranscriptionQuality quality)
    {
        if (_songQuality == quality || _downloadQuality == quality)
            return true;

        lock (_sync)
        {
            return IsBatchRunning && BatchItems.Any(item => item.Quality == quality
                && item.State is TranscriptionItemState.Pending or TranscriptionItemState.Working);
        }
    }

    /// <summary>Borra el modelo después de preguntar; no lo hace si está en uso. Devuelve si lo borró.</summary>
    internal bool TryDeleteModel(TranscriptionQuality quality)
    {
        var name = QualityName(quality);
        if (IsModelInUse(quality))
        {
            _dialogs.ShowError(string.Format(Strings.TranscribeDeleteInUse, name));
            return false;
        }

        var size = FormatSize(WhisperModels.For(quality).Bytes);
        if (!_dialogs.Confirm(string.Format(Strings.TranscribeDeleteConfirm, name, size)))
            return false;

        if (!_setup.DeleteModel(quality))
        {
            _dialogs.ShowError(string.Format(Strings.TranscribeDeleteFailed, name));
            return false;
        }

        InstallationChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// Al cerrar: si hay algo en marcha pregunta y, con un sí, lo cancela todo. Devuelve <c>false</c> si hay que seguir abierto.
    /// </summary>
    internal bool ConfirmLeave()
    {
        if (!IsAnythingRunning)
            return true;

        if (!_dialogs.Confirm(Strings.TranscribeLeaveConfirm))
            return false;

        CancelAll();
        return true;
    }

    internal void CancelAll()
    {
        _workCancellation?.Cancel();
        _batchCancellation?.Cancel();
    }

    public void Dispose()
    {
        CancelAll();
        _elapsedTimer.Stop();
    }

    /// <summary>La canción abierta dejó de ser la del trabajo: se abrió otro proyecto o se cerró este.</summary>
    internal void OnProjectReset() => DropSongWork();

    /// <summary>Se cargó un audio en el proyecto; si no es el mismo que el del trabajo, el trabajo ya no vale.</summary>
    internal void OnAudioLoaded(string path, int durationMs)
    {
        if (!_workIsSong && _pending is null)
            return;

        // Volver a elegir el mismo audio no cambia la canción.
        if (_workAudio is { } audio && SamePath(audio.Path, path) && audio.DurationMs == durationMs)
            return;
        if (_workAudio is null && _pending is { } pending && SamePath(pending.AudioPath, path) && pending.DurationMs == durationMs)
            return;

        DropSongWork();
    }

    private void DropSongWork()
    {
        if (_workIsSong && _workCancellation is { } cancellation)
        {
            _songChanged = true;
            cancellation.Cancel();
        }

        if (_pending is not null)
        {
            ClearPending();
            StatusText = Strings.TranscribeStatusSongChanged;
        }
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    internal void Tick()
    {
        if (_stage is not null)
            RefreshSongStatus();
    }

    private void StopTimerIfIdle()
    {
        if (!IsWorking && !IsBatchRunning)
            _elapsedTimer.Stop();
    }

    private void RefreshBar()
    {
        if (IsDownloading)
            StatusBarText = string.Format(Strings.TranscribeBarDownloading, (int)Math.Floor(Progress * 100));
        else if (IsWorking)
            StatusBarText = Strings.TranscribeBarWorking;
        else if (IsBatchRunning)
            StatusBarText = string.Format(Strings.TranscribeBarBatch, Math.Min(_batchFinished + 1, _batchQueued), _batchQueued);
        else
            StatusBarText = "";
    }

    internal string QualityName(TranscriptionQuality quality) => Qualities.First(option => option.Value == quality).Label;

    /// <summary>Tamaño con MB por debajo de 1000 MB y GB con dos decimales por encima.</summary>
    internal static string FormatSize(long bytes)
    {
        var spanish = CultureInfo.GetCultureInfo("es-ES");
        var megabytes = bytes / 1_000_000.0;
        return megabytes < 1000
            ? string.Format(Strings.TranscribeSizeMegabytes, Math.Round(megabytes).ToString("0", spanish))
            : string.Format(Strings.TranscribeSizeGigabytes, (bytes / 1_000_000_000.0).ToString("0.00", spanish));
    }

    private static string FormatElapsed(long milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    private sealed record PendingResult(List<LyricLine> Lines, string Language, string AudioPath, int DurationMs, int Version);
}
