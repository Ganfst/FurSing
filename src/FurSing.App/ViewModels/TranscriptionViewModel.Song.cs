using System.IO;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Model;
using FurSing.Core.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>«Esta canción»: la transcripción de la canción abierta y lo que se hace con el resultado.</summary>
public sealed partial class TranscriptionViewModel
{
    private bool _workIsSong;

    [RelayCommand(CanExecute = nameof(CanTranscribeSong))]
    private async Task TranscribeSongAsync()
    {
        if (!CheckRuntime() || _main.Document.Project.Audio is not { } audio)
            return;

        var quality = Quality;
        var language = Language;
        var plan = PlanDownloads(quality);
        if (!plan.IsEmpty && !_dialogs.Confirm(DownloadQuestion(plan)))
            return;

        var version = _main.Document.Version;
        ClearPending();
        var work = BeginWork(isSong: true, quality);
        _workAudio = (audio.Path, audio.DurationMs);
        var token = work.Token;
        try
        {
            if (!plan.IsEmpty && !await DownloadAsync(plan, token))
                return;

            var result = await RecogniseSongAsync(audio.Path, quality, language, token);

            // La canción pudo cambiar justo cuando el programa terminaba.
            token.ThrowIfCancellationRequested();
            if (_main.Document.Version != version)
                throw new OperationCanceledException(token);

            FinishSong(result, audio, version);
        }
        catch (OperationCanceledException)
        {
            StatusText = _songChanged ? Strings.TranscribeStatusSongChanged : Strings.TranscribeStatusCancelled;
        }
        catch (TranscriptionException ex)
        {
            ErrorDetails = ex.Details ?? "";
            StatusText = Strings.TranscribeStatusFailed;
            _dialogs.ShowError(FailureText(ex, Path.GetFileName(audio.Path)));
        }
        finally
        {
            EndWork(work);
        }
    }

    private CancellationTokenSource BeginWork(bool isSong, TranscriptionQuality? quality = null)
    {
        var work = new CancellationTokenSource();
        _workCancellation = work;
        _workIsSong = isSong;
        _songQuality = quality;
        _songChanged = false;
        ErrorDetails = "";
        StatusText = "";
        Progress = 0;
        IsProgressKnown = false;
        IsWorking = true;
        return work;
    }

    private void EndWork(CancellationTokenSource work)
    {
        _workCancellation = null;
        _workAudio = null;
        _songQuality = null;
        _workIsSong = false;
        _stage = null;
        IsProgressKnown = false;
        Progress = 0;
        IsWorking = false;
        work.Dispose();
    }

    private async Task<TranscriptionResult> RecogniseSongAsync(
        string audioPath, TranscriptionQuality quality, string language, CancellationToken token)
    {
        TaskCompletionSource turn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync)
            _songTurn = turn;

        try
        {
            // Si la cola de la carpeta está reconociendo otra canción, esta va justo después de ella.
            if (_engineGate.CurrentCount == 0)
                StatusText = Strings.TranscribeStatusWaiting;

            await _engineGate.WaitAsync(token);
            try
            {
                StartStage();
                var progress = new UiProgress<TranscriptionProgress>(value =>
                {
                    if (token.IsCancellationRequested || _stage is null)
                        return;

                    _stage = value.Stage;
                    _stageFraction = Math.Clamp(value.Fraction, 0, 1);
                    IsProgressKnown = value.Stage == TranscriptionStage.Recognising;
                    Progress = IsProgressKnown ? _stageFraction : 0;
                    RefreshSongStatus();
                });

                return await RunEngineAsync(audioPath, quality, language, progress, token);
            }
            finally
            {
                _engineGate.Release();
            }
        }
        finally
        {
            lock (_sync)
                _songTurn = null;
            turn.SetResult();
        }
    }

    private void StartStage()
    {
        _stage = TranscriptionStage.PreparingAudio;
        _stageFraction = 0;
        _recognitionStartedAt = _clock();
        IsProgressKnown = false;
        Progress = 0;
        _elapsedTimer.Start();
        RefreshSongStatus();
    }

    private void RefreshSongStatus()
    {
        StatusText = _stage switch
        {
            TranscriptionStage.PreparingAudio => Strings.TranscribeStatusPreparing,
            TranscriptionStage.Recognising => string.Format(
                Strings.TranscribeStatusRecognising, (int)Math.Floor(_stageFraction * 100), FormatElapsed(_clock() - _recognitionStartedAt)),
            TranscriptionStage.ReadingResult => Strings.TranscribeStatusReading,
            _ => StatusText,
        };
    }

    private void FinishSong(TranscriptionResult result, AudioReference audio, int version)
    {
        var lines = ToLines(result, audio.DurationMs);
        if (lines.Count == 0)
        {
            StatusText = Strings.TranscribeStatusNoWords;
            _dialogs.ShowError(Strings.TranscribeNoWordsMessage);
            return;
        }

        if (_main.ProjectHasLyrics)
        {
            _pending = new PendingResult(lines, result.Language, audio.Path, audio.DurationMs, version);
            PendingSummary = Summary(Strings.TranscribePendingSummary, lines);
            HasPendingResult = true;
            StatusText = "";
            return;
        }

        _main.ApplyTranscribedLyrics(lines, result.Language);
        ReportApplied(lines);
    }

    private List<LyricLine> ToLines(TranscriptionResult result, int durationMs) =>
        SubtitleConverter.ToLyricLines(TranscriptLines.Build(result), durationMs > 0 ? durationMs : null, _main.PhraseEndCapMs);

    private static string Summary(string format, List<LyricLine> lines) =>
        string.Format(format, lines.Count, lines.Sum(line => line.Words.Count));

    private void ReportApplied(List<LyricLine> lines)
    {
        StatusText = Summary(Strings.TranscribeStatusReady, lines);
        _main.StatusText = StatusText;
    }

    private bool CanApplyPending => HasPendingResult && CanStart;

    [RelayCommand(CanExecute = nameof(CanApplyPending))]
    private void ApplyPending()
    {
        if (_pending is not { } pending)
            return;

        if (_main.Document.Version != pending.Version)
        {
            ClearPending();
            StatusText = Strings.TranscribeStatusSongChanged;
            return;
        }

        if (_main.ProjectHasLyrics && !_main.ConfirmReplaceLyrics())
            return;

        ClearPending();
        _main.ApplyTranscribedLyrics(pending.Lines, pending.Language);
        ReportApplied(pending.Lines);
    }

    [RelayCommand(CanExecute = nameof(HasPendingResult))]
    private void DiscardPending()
    {
        ClearPending();
        StatusText = "";
    }

    private void ClearPending()
    {
        _pending = null;
        HasPendingResult = false;
        PendingSummary = "";
    }
}
