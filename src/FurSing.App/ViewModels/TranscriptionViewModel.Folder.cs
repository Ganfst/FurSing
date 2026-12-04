using System.IO;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Languages;
using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Transcription;
using FurSing.Media;

namespace FurSing.App.ViewModels;

/// <summary>«Una carpeta…»: la cola que transcribe cada canción de una carpeta y guarda su proyecto junto al audio.</summary>
public sealed partial class TranscriptionViewModel
{
    private enum SaveOutcome
    {
        Saved,
        SavedWithoutLyrics,
        AlreadyExists,
    }

    private Task? _batchTask;
    private string _stopMessage = "";

    /// <summary>La tarea de la cola de la carpeta, para quien quiera esperar a que acabe (las pruebas).</summary>
    internal Task? BatchTask => _batchTask;

    private bool CanTranscribeFolder => CanStart && !IsWorking;

    [RelayCommand(CanExecute = nameof(CanTranscribeFolder))]
    private async Task TranscribeFolderAsync()
    {
        if (!CheckRuntime() || _dialogs.PickFolder(Strings.TranscribeFolderDialogTitle) is not { } folder)
            return;

        IReadOnlyList<BatchItem> plan;
        try
        {
            plan = await Task.Run(() =>
                BatchPlan.Build(folder, Directory.GetFiles(folder), AudioFormats.Extensions, File.Exists));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _dialogs.ShowError(string.Format(Strings.TranscribeFolderListFailed, folder));
            return;
        }

        var toDo = plan.Count(item => item.State == BatchItemState.Pending);
        var skipped = plan.Count - toDo;
        if (plan.Count == 0)
        {
            _dialogs.ShowError(Strings.TranscribeFolderEmpty);
            return;
        }

        if (toDo == 0)
        {
            var withProject = plan.Count(item => item.SkipReason == BatchSkipReason.ProjectExists);
            _dialogs.ShowError(string.Format(Strings.TranscribeFolderNothing, plan.Count, withProject));
            return;
        }

        var quality = Quality;
        var language = Language;
        var downloads = PlanDownloads(quality);
        var question = string.Format(
            Strings.TranscribeFolderQuestion,
            toDo == 1 ? Strings.TranscribeSongsOne : string.Format(Strings.TranscribeSongsMany, toDo),
            QualityName(quality),
            skipped > 0 ? string.Format(Strings.TranscribeFolderQuestionSkipped, skipped) : "",
            downloads.IsEmpty
                ? ""
                : string.Format(Strings.TranscribeFolderQuestionDownload, DownloadList(downloads), DownloadSources(downloads), _setup.Folder));
        if (!_dialogs.Confirm(question))
            return;

        if (!downloads.IsEmpty)
        {
            var work = BeginWork(isSong: false);
            try
            {
                if (!await DownloadAsync(downloads, work.Token))
                    return;
            }
            finally
            {
                EndWork(work);
            }
        }

        Enqueue(folder, plan, quality, language);
    }

    // Una segunda carpeta con la cola en marcha se añade al final; con la cola parada empieza una lista nueva.
    private void Enqueue(string folder, IReadOnlyList<BatchItem> plan, TranscriptionQuality quality, string language)
    {
        CancellationTokenSource? start = null;
        lock (_sync)
        {
            if (!_batchLoopRunning)
            {
                BatchItems.Clear();
                _batchQueued = 0;
                _batchFinished = 0;
                _batchLoopRunning = true;
                start = _batchCancellation = new CancellationTokenSource();
            }

            foreach (var item in plan)
            {
                var pending = item.State == BatchItemState.Pending;
                BatchItems.Add(new TranscriptionBatchItem(
                    item.AudioPath, item.ProjectPath, quality, language,
                    pending ? TranscriptionItemState.Pending : TranscriptionItemState.Skipped,
                    pending ? Strings.TranscribeItemPending
                        : item.SkipReason == BatchSkipReason.DuplicateName ? Strings.TranscribeItemSkippedDuplicate
                        : Strings.TranscribeItemSkippedExists));
                if (pending)
                    _batchQueued++;
            }

            _batchFolder = folder;
            HasBatch = true;
            IsBatchRunning = true;
            ShowProgressSummary(null, null);
        }

        if (start is not null)
            _batchTask = RunBatchAsync(start);
    }

    private async Task RunBatchAsync(CancellationTokenSource batch)
    {
        var token = batch.Token;
        try
        {
            while (TakeNext() is { } item)
            {
                await AcquireEngineAsync(token);
                bool keepGoing;
                try
                {
                    keepGoing = await ProcessItemAsync(item, token);
                }
                finally
                {
                    _engineGate.Release();
                }

                _batchFinished++;
                if (keepGoing)
                    continue;

                StopQueue();
                return;
            }
        }
        catch (OperationCanceledException)
        {
            CancelRest();
        }
    }

    // La siguiente canción por hacer; sin ninguna, la cola termina en el mismo instante en que se decide.
    private TranscriptionBatchItem? TakeNext()
    {
        lock (_sync)
        {
            var next = BatchItems.FirstOrDefault(item => item.State == TranscriptionItemState.Pending);
            if (next is null)
                FinishLoop(cancelled: false);

            return next;
        }
    }

    // «Esta canción» pedida con la cola en marcha va justo después de la que se está haciendo: la cola cede el motor.
    private async Task AcquireEngineAsync(CancellationToken token)
    {
        while (true)
        {
            TaskCompletionSource? turn;
            lock (_sync)
                turn = _songTurn;

            if (turn is not null)
            {
                await turn.Task.WaitAsync(token);
                continue;
            }

            await _engineGate.WaitAsync(token);
            lock (_sync)
                turn = _songTurn;

            if (turn is null)
                return;

            _engineGate.Release();
        }
    }

    private void StopQueue()
    {
        lock (_sync)
        {
            MarkUnfinished(TranscriptionItemState.Cancelled, Strings.TranscribeItemCancelled);
            FinishLoop(cancelled: true);
        }

        _dialogs.ShowError(string.Format(Strings.TranscribeBatchStopped, _stopMessage));
    }

    private void CancelRest()
    {
        lock (_sync)
        {
            MarkUnfinished(TranscriptionItemState.Cancelled, Strings.TranscribeItemCancelled);
            FinishLoop(cancelled: true);
        }
    }

    private void MarkUnfinished(TranscriptionItemState state, string text)
    {
        foreach (var item in BatchItems.Where(item => item.State is TranscriptionItemState.Pending or TranscriptionItemState.Working))
            item.Set(state, text);
    }

    private void FinishLoop(bool cancelled)
    {
        _batchLoopRunning = false;
        BatchSummary = string.Format(
            cancelled ? Strings.TranscribeBatchCancelled : Strings.TranscribeBatchDone,
            BatchItems.Count(item => item.State == TranscriptionItemState.Done),
            BatchItems.Count(item => item.State == TranscriptionItemState.Skipped),
            BatchItems.Count(item => item.State == TranscriptionItemState.Failed));
        IsBatchRunning = false;
        _batchCancellation?.Dispose();
        _batchCancellation = null;
    }

    private void ShowProgressSummary(TranscriptionBatchItem? item, int? percent)
    {
        var position = Math.Min(_batchFinished + 1, _batchQueued);
        BatchSummary = item is null
            ? string.Format(Strings.TranscribeBatchProgressStart, position, _batchQueued, BatchItems.FirstOrDefault(i => i.State == TranscriptionItemState.Pending)?.Name ?? "")
            : percent is { } value
                ? string.Format(Strings.TranscribeBatchProgress, position, _batchQueued, item.Name, value)
                : string.Format(Strings.TranscribeBatchProgressStart, position, _batchQueued, item.Name);
        RefreshBar();
    }

    /// <summary>Hace una canción. Devuelve <c>false</c> si el fallo se repetiría con todas y la cola debe parar.</summary>
    private async Task<bool> ProcessItemAsync(TranscriptionBatchItem item, CancellationToken token)
    {
        item.Set(TranscriptionItemState.Working, Strings.TranscribeItemWorking);
        ShowProgressSummary(item, null);

        // Nunca se sobrescribe un proyecto: si apareció desde que se hizo el plan, se omite.
        if (File.Exists(item.ProjectPath))
        {
            item.Set(TranscriptionItemState.Skipped, Strings.TranscribeItemSkippedExists);
            return true;
        }

        var duration = await Task.Run(() => _audioDuration(item.AudioPath), token);
        if (duration is not { } durationMs)
        {
            item.Set(TranscriptionItemState.Failed, string.Format(
                Strings.TranscribeItemFailed, string.Format(Strings.TranscribeErrorAudioUnreadable, item.Name)));
            return true;
        }

        var cap = _main.PhraseEndCapMs;
        try
        {
            var progress = new UiProgress<TranscriptionProgress>(value =>
            {
                if (token.IsCancellationRequested || item.State != TranscriptionItemState.Working
                    || value.Stage != TranscriptionStage.Recognising)
                    return;

                var percent = (int)Math.Floor(Math.Clamp(value.Fraction, 0, 1) * 100);
                item.StateText = string.Format(Strings.TranscribeItemWorkingPercent, percent);
                ShowProgressSummary(item, percent);
            });

            var result = await RunEngineAsync(item.AudioPath, item.Quality, item.Language, progress, token);
            var outcome = await Task.Run(() => SaveProject(item, result, durationMs, cap), token);
            switch (outcome)
            {
                case SaveOutcome.AlreadyExists:
                    item.Set(TranscriptionItemState.Skipped, Strings.TranscribeItemSkippedExists);
                    break;
                case SaveOutcome.SavedWithoutLyrics:
                    item.Set(TranscriptionItemState.Done, Strings.TranscribeItemDoneNoWords);
                    break;
                default:
                    item.Set(TranscriptionItemState.Done, Strings.TranscribeItemDone);
                    break;
            }

            return true;
        }
        catch (TranscriptionException ex)
        {
            var text = FailureText(ex, item.Name);
            ErrorDetails = ex.Details ?? "";
            item.Set(TranscriptionItemState.Failed, string.Format(Strings.TranscribeItemFailed, text));

            // Que falte el programa, el modelo o el runtime se repetiría con cada canción.
            if (ex.Reason is TranscriptionFailure.EngineMissing or TranscriptionFailure.ModelMissing or TranscriptionFailure.RuntimeMissing)
            {
                _stopMessage = text;
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or InvalidOperationException)
        {
            // Además de los fallos de disco, el escritor de JSON rechaza textos con caracteres sueltos no válidos.
            item.Set(TranscriptionItemState.Failed, string.Format(Strings.TranscribeItemFailed, Strings.TranscribeErrorSaveFailed));
            return true;
        }
    }

    // Sin palabras reconocidas la canción también tiene su proyecto, con el audio y sin letra.
    private static SaveOutcome SaveProject(TranscriptionBatchItem item, TranscriptionResult result, int durationMs, int phraseEndCapMs)
    {
        var lines = SubtitleConverter.ToLyricLines(TranscriptLines.Build(result), durationMs, phraseEndCapMs);
        var project = new KaraokeProject
        {
            Metadata = new SongMetadata { Title = Path.GetFileNameWithoutExtension(item.AudioPath) },
            Audio = new AudioReference { Path = item.AudioPath, DurationMs = durationMs },
            Lines = lines,
        };

        var language = !string.IsNullOrWhiteSpace(result.Language) ? result.Language
            : item.Language != AutoLanguage ? item.Language
            : null;
        if (language is not null)
            project.Languages = [.. LanguageCodes.Normalize([language])];

        if (File.Exists(item.ProjectPath))
            return SaveOutcome.AlreadyExists;

        ProjectFile.Save(project, item.ProjectPath);
        return lines.Count == 0 ? SaveOutcome.SavedWithoutLyrics : SaveOutcome.Saved;
    }
}
