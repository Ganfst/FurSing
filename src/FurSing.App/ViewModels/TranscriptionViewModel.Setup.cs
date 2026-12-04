using System.Globalization;
using FurSing.App.Resources;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>Las comprobaciones previas de los dos modos: el runtime, y el programa y el modelo, que se descargan si faltan.</summary>
public sealed partial class TranscriptionViewModel
{
    private sealed record DownloadPlan(bool Engine, bool Model, TranscriptionQuality Quality)
    {
        public bool IsEmpty => !Engine && !Model;
    }

    internal static string RuntimeMissingText => string.Format(Strings.TranscribeRuntimeMissing, Strings.TranscribeRuntimeHint);

    /// <summary>Sin el runtime de Visual C++ el programa no arranca: se dice antes de descargar nada.</summary>
    private bool CheckRuntime()
    {
        if (_setup.IsRuntimeInstalled)
            return true;

        _dialogs.ShowError(RuntimeMissingText);
        return false;
    }

    private DownloadPlan PlanDownloads(TranscriptionQuality quality) =>
        new(_setup.FindEngine() is null, !_setup.IsModelInstalled(quality), quality);

    private string DownloadList(DownloadPlan plan)
    {
        var items = new List<string>();
        if (plan.Engine)
            items.Add(string.Format(Strings.TranscribeDownloadEngineItem, FormatSize(WhisperModels.Engine.Bytes)));
        if (plan.Model)
        {
            items.Add(string.Format(
                Strings.TranscribeDownloadModelItem, QualityName(plan.Quality), FormatSize(WhisperModels.For(plan.Quality).Bytes)));
        }

        return string.Join('\n', items);
    }

    private static string DownloadSources(DownloadPlan plan)
    {
        var hosts = new List<string>();
        if (plan.Engine)
            hosts.Add(new Uri(WhisperModels.Engine.Url).Host);
        if (plan.Model)
            hosts.Add(new Uri(WhisperModels.For(plan.Quality).Url).Host);

        return LanguageNames.Join(hosts.Distinct());
    }

    private string DownloadQuestion(DownloadPlan plan) =>
        string.Format(Strings.TranscribeDownloadQuestion, DownloadList(plan), DownloadSources(plan), _setup.Folder);

    /// <summary>
    /// Descarga lo que falta, con avance en el estado. Devuelve <c>false</c> si se canceló o falló (ya se
    /// avisó); lo descargado a medias queda para reanudar la próxima vez.
    /// </summary>
    private async Task<bool> DownloadAsync(DownloadPlan plan, CancellationToken token)
    {
        _downloadQuality = plan.Model ? plan.Quality : null;
        IsDownloading = true;
        IsProgressKnown = false;
        Progress = 0;
        try
        {
            if (plan.Engine)
            {
                await _setup.InstallEngineAsync(DownloadProgress(Strings.TranscribeStatusDownloadingEngine, token), token);
                if (_setup.FindEngine() is null)
                {
                    _dialogs.ShowError(Strings.TranscribeErrorEngineMissing);
                    StatusText = Strings.TranscribeStatusFailed;
                    return false;
                }
            }

            if (plan.Model)
            {
                await _setup.InstallModelAsync(plan.Quality, DownloadProgress(Strings.TranscribeStatusDownloadingModel, token), token);
                if (!_setup.IsModelInstalled(plan.Quality))
                {
                    _dialogs.ShowError(Strings.TranscribeErrorModelMissing);
                    StatusText = Strings.TranscribeStatusFailed;
                    return false;
                }
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            StatusText = _songChanged ? Strings.TranscribeStatusSongChanged : Strings.TranscribeStatusDownloadCancelled;
            return false;
        }
        catch (DownloadException ex)
        {
            // Una descarga cancelada que el servidor cortó a la vez no es un fallo del usuario.
            if (token.IsCancellationRequested)
            {
                StatusText = _songChanged ? Strings.TranscribeStatusSongChanged : Strings.TranscribeStatusDownloadCancelled;
                return false;
            }

            _dialogs.ShowError(string.Format(Strings.TranscribeDownloadFailed, DownloadReason(ex.Reason)));
            StatusText = Strings.TranscribeStatusFailed;
            return false;
        }
        finally
        {
            _downloadQuality = null;
            IsDownloading = false;
            IsProgressKnown = false;
            Progress = 0;
            InstallationChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private UiProgress<DownloadProgress> DownloadProgress(string format, CancellationToken token) => new(value =>
    {
        // Un aviso rezagado de una descarga cancelada no debe pisar el estado que dejó la cancelación.
        if (token.IsCancellationRequested || !IsDownloading)
            return;

        var known = value.TotalBytes > 0;
        Progress = known ? Math.Clamp((double)value.BytesDone / value.TotalBytes, 0, 1) : 0;
        IsProgressKnown = known;
        StatusText = known
            ? string.Format(format, (int)Math.Floor(Progress * 100), FormatPart(value.BytesDone, value.TotalBytes), FormatSize(value.TotalBytes))
            : Strings.TranscribeStatusDownloadStarting;
    });

    // El avance va en la misma unidad que el total, sin repetirla: «200 de 539 MB».
    private static string FormatPart(long done, long total)
    {
        var spanish = CultureInfo.GetCultureInfo("es-ES");
        return total / 1_000_000.0 < 1000
            ? Math.Round(done / 1_000_000.0).ToString("0", spanish)
            : (done / 1_000_000_000.0).ToString("0.00", spanish);
    }

    private static string DownloadReason(DownloadFailure reason) => reason switch
    {
        DownloadFailure.Http => Strings.TranscribeDownloadReasonHttp,
        DownloadFailure.WrongSize or DownloadFailure.WrongHash => Strings.TranscribeDownloadReasonCorrupt,
        DownloadFailure.BadArchive or DownloadFailure.MissingFile => Strings.TranscribeDownloadReasonArchive,
        DownloadFailure.Disk => Strings.TranscribeDownloadReasonDisk,
        DownloadFailure.AlreadyDownloading => Strings.TranscribeDownloadReasonBusy,
        _ => Strings.TranscribeDownloadReasonNetwork,
    };

    /// <summary>El texto de un fallo del motor según su razón.</summary>
    private static string FailureText(TranscriptionException failure, string audioName) => failure.Reason switch
    {
        TranscriptionFailure.RuntimeMissing => RuntimeMissingText,
        TranscriptionFailure.EngineMissing => Strings.TranscribeErrorEngineMissing,
        TranscriptionFailure.ModelMissing => Strings.TranscribeErrorModelMissing,
        TranscriptionFailure.AudioUnreadable => string.Format(Strings.TranscribeErrorAudioUnreadable, audioName),
        TranscriptionFailure.NoResult => Strings.TranscribeErrorNoResult,
        _ => Strings.TranscribeErrorEngineFailed,
    };

    /// <summary>Lo que se pide al programa: el programa, el modelo del nivel y como mucho cuatro hilos.</summary>
    private async Task<TranscriptionResult> RunEngineAsync(
        string audioPath, TranscriptionQuality quality, string language, IProgress<TranscriptionProgress> progress, CancellationToken token)
    {
        var enginePath = _setup.FindEngine()
            ?? throw new TranscriptionException(TranscriptionFailure.EngineMissing, Strings.TranscribeErrorEngineMissing);
        if (!_setup.IsModelInstalled(quality))
            throw new TranscriptionException(TranscriptionFailure.ModelMissing, Strings.TranscribeErrorModelMissing);

        var request = new TranscriptionRequest(
            audioPath, enginePath, _setup.ModelPath(quality), _setup.DtwPreset(quality), language,
            Math.Min(4, WhisperEngine.RecommendedThreads));

        // Fuera del hilo de la interfaz: preparar el audio es trabajo de decodificación.
        return await Task.Run(() => _engine.TranscribeAsync(request, progress, token), token);
    }
}
