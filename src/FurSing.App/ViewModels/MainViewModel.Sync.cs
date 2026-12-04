using System.IO;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    // Tras terminar una pasada el usuario sigue tocando Espacio por inercia: durante este tiempo
    // no se interpreta como pausa ni reanudación.
    private const long SpaceGuardMs = 400;

    private SyncSession? _session;
    private bool _cursorPlacedWhilePaused;
    private long _spaceGuardUntil;

    [ObservableProperty]
    private string _syncHint = "";

    [ObservableProperty]
    private string _syncProgressText = "";

    [ObservableProperty]
    private string _startSyncLabel = Strings.StartSync;

    /// <summary>Reloj en milisegundos que usa la guarda de Espacio. Los tests lo sustituyen.</summary>
    internal Func<long> TickSource { get; set; } = static () => Environment.TickCount64;

    // ---- Estado visible: pista, progreso y comandos ----

    partial void OnIsSyncingChanged(bool value)
    {
        Lyrics.IsSyncing = value;
        RefreshSyncState();
    }

    partial void OnHasAudioChanged(bool value)
    {
        NotifyAudioChanged();
        RefreshSyncState();
    }

    /// <summary>Recalcula la pista, el progreso, la etiqueta del botón y los comandos que dependen de la letra.</summary>
    private void RefreshSyncState()
    {
        var stats = LyricsTiming.Count(_document.Project.Lines);

        SyncProgressText = stats.TotalWords > 0
            ? string.Format(Strings.SyncProgressFormat, stats.SyncedWords, stats.TotalWords)
            : "";
        StartSyncLabel = stats.SyncedWords > 0 ? Strings.ResumeSync : Strings.StartSync;

        // El plan se calcula una vez: de él salen la pista de sincronización y el estado de la guía.
        var positionMs = LyricsTiming.ToMilliseconds(_player.Position);
        SyncStartPlan? plan = !IsSyncing && HasAudio && stats.TotalWords > 0
            ? LyricsTiming.PlanStart(_document.Project.Lines, positionMs, _cursorPlacedWhilePaused, CreateTimingOptions())
            : null;
        SyncHint = IsSyncing ? "" : BuildSyncHint(plan, positionMs);

        StartSyncCommand.NotifyCanExecuteChanged();
        ClearSyncCommand.NotifyCanExecuteChanged();
        ClearSyncFromPositionCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();

        UpdateGuide(stats, plan);
    }

    private string BuildSyncHint(SyncStartPlan? plan, int positionMs)
    {
        if (!HasAudio)
            return Strings.SyncHintNoAudio;

        return plan is null ? Strings.SyncHintNoLyrics : HintFor(plan.Value, positionMs);
    }

    private string HintFor(SyncStartPlan plan, int positionMs)
    {
        var word = plan.Word is { } next ? WordText(next) : "";
        switch (plan.Outcome)
        {
            case SyncStartOutcome.NothingToMark:
                return Strings.SyncHintAllSynced;
            case SyncStartOutcome.NoRoom:
                return string.Format(Strings.SyncHintNoRoom, word);
            case SyncStartOutcome.PastAudioEnd:
                return Strings.SyncHintPastAudioEnd;
        }

        if (plan.StartMs == 0)
            return string.Format(Strings.SyncHintFromStart, word);

        var time = FormatTime(plan.StartMs / 1000.0);
        return string.Format(plan.StartMs == positionMs ? Strings.SyncHintFromCurrent : Strings.SyncHintFromPreRoll, word, time);
    }

    private string WordText(WordRef word) => _document.Project.Lines[word.Line].Words[word.Word].Text;

    /// <summary>Posición que oye el usuario: la del reproductor menos la latencia de salida.</summary>
    private int HeardPositionMs() =>
        LyricsTiming.CompensateMarkTime(LyricsTiming.ToMilliseconds(_player.Position), 0, _settings.LatencyCompensationMs);

    /// <summary>Resalta la palabra que se está oyendo y mueve el cursor de la línea de tiempo.</summary>
    private void UpdateHighlight()
    {
        var heardMs = HeardPositionMs();
        PlayheadMs = heardMs;
        Lyrics.SetSinging(LyricsTiming.FindWordAt(_document.Project.Lines, heardMs));
    }

    private TimingOptions CreateTimingOptions()
    {
        var durationMs = HasAudio
            ? LyricsTiming.ToMilliseconds(_player.Duration)
            : _document.Project.Audio?.DurationMs ?? 0;
        return new TimingOptions(durationMs, _settings.PhraseEndCapMs);
    }

    // ---- Iniciar ----

    private bool CanStartSync() =>
        HasAudio && !IsLoadingAudio && !IsSyncing
        && LyricsTiming.Count(_document.Project.Lines).UnsyncedWords > 0;

    [RelayCommand(CanExecute = nameof(CanStartSync))]
    private void StartSync()
    {
        var lines = _document.Project.Lines;
        var session = new SyncSession(lines, CreateTimingOptions(), _settings.LatencyCompensationMs);
        var positionMs = LyricsTiming.ToMilliseconds(_player.Position);

        var plan = session.Begin(positionMs, _cursorPlacedWhilePaused);
        if (plan.Outcome != SyncStartOutcome.Ready || plan.Word is not { } first)
        {
            StatusText = HintFor(plan, positionMs);
            return;
        }

        try
        {
            if (_player.IsPlaying)
                _player.Pause();

            _previewSmoothClock.Reset();
            _player.Position = TimeSpan.FromMilliseconds(plan.StartMs);
            _player.Play();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException)
        {
            session.Stop();
            SetPlaying(_player.IsPlaying);
            _dialogs.ShowError(Strings.PlaybackFailed);
            return;
        }

        SetPlaying(true);
        _session = session;
        IsSyncing = true;
        ShowModule(AppModule.Sync);
        StatusText = string.Format(Strings.StatusSyncing, WordText(first));
        OnTick();
    }

    // ---- Marcar y deshacer ----

    /// <summary>Marca la palabra siguiente con la posición actual del audio (Espacio durante la sincronización).</summary>
    /// <param name="queueDelayMs">Retraso entre la pulsación y su proceso, para descontarlo.</param>
    internal void MarkWord(int queueDelayMs)
    {
        // Lo primero es leer la posición: cualquier otra cosa retrasaría la marca.
        var positionMs = LyricsTiming.ToMilliseconds(_player.Position);
        if (_session is not { } session || !IsSyncing || !_player.IsPlaying)
            return;

        var result = session.Tap(positionMs, queueDelayMs);
        var lines = _document.Project.Lines;

        if (!result.IsAccepted)
        {
            ShowRejectedMark(result);
            return;
        }

        _document.MarkDirty();
        Lyrics.RefreshStates(lines);
        UpdateHighlight();
        RefreshSyncState();

        if (!session.IsRunning)
        {
            StopSync(SyncStopReason.Completed);
            return;
        }

        if (session.NextWord is { } next)
            StatusText = string.Format(Strings.StatusSyncing, WordText(next));
    }

    private void ShowRejectedMark(MarkResult result)
    {
        if (result.Word is not { } word)
            return;

        var text = WordText(word);
        switch (result.Outcome)
        {
            case MarkOutcome.TooCloseToPrevious:
                var previous = LyricsTiming.GetSyncedNeighbours(_document.Project.Lines, word).Previous;
                StatusText = string.Format(Strings.StatusMarkTooEarly, previous is { } p ? WordText(p) : "", text);
                break;
            case MarkOutcome.TooCloseToNext:
            case MarkOutcome.NoRoom:
                StatusText = string.Format(Strings.StatusMarkTooLate, text);
                break;
            case MarkOutcome.PastAudioEnd:
                StatusText = Strings.StatusMarkPastEnd;
                break;
        }
    }

    /// <summary>Deshace la última marca y vuelve un poco atrás para repetirla (Retroceso durante la sincronización).</summary>
    internal void UndoLastMark()
    {
        if (_session is not { } session || !IsSyncing)
            return;

        if (session.Undo() is not { } undo)
        {
            StatusText = Strings.StatusNothingToUndo;
            return;
        }

        _document.MarkDirty();
        Lyrics.RefreshStates(_document.Project.Lines);

        // La marca ya está deshecha; si el salto falla, la sincronización se detiene con su aviso.
        if (!TrySeek(TimeSpan.FromMilliseconds(undo.RewindToMs)))
            return;

        OnTick();
        RefreshSyncState();
        StatusText = string.Format(Strings.StatusMarkUndone, WordText(undo.Word));
    }

    // ---- Detener ----

    /// <summary>
    /// Termina la pasada de sincronización. Es idempotente. Las marcas hechas se conservan siempre.
    /// </summary>
    internal void StopSync(SyncStopReason reason)
    {
        if (_session is not { } session)
            return;

        _session = null;
        session.Stop();
        IsSyncing = false;
        _cursorPlacedWhilePaused = false;

        // Completed deja el audio sonando; AudioEnded y PlaybackFailed lo encuentran ya parado.
        if (reason is not (SyncStopReason.Completed or SyncStopReason.AudioEnded or SyncStopReason.PlaybackFailed))
        {
            _player.Pause();
            SetPlaying(false);
        }

        if (reason is SyncStopReason.Completed or SyncStopReason.ReachedMarkedWord or SyncStopReason.AudioEnded)
            _spaceGuardUntil = TickSource() + SpaceGuardMs;

        var stats = LyricsTiming.Count(_document.Project.Lines);
        var status = reason switch
        {
            SyncStopReason.UserStopped or SyncStopReason.PlaybackFailed =>
                string.Format(Strings.StatusSyncStopped, stats.SyncedWords, stats.TotalWords),
            SyncStopReason.Completed => string.Format(Strings.StatusSyncCompleted, stats.SyncedWords),
            SyncStopReason.AudioEnded => string.Format(Strings.StatusAudioEnded, stats.UnsyncedWords),
            SyncStopReason.ReachedMarkedWord => Strings.StatusReachedMarkedWord,
            SyncStopReason.WindowDeactivated =>
                string.Format(Strings.StatusFocusLost, stats.SyncedWords, stats.TotalWords),
            _ => null,
        };

        if (status is not null)
            StatusText = status;

        Lyrics.RefreshStates(_document.Project.Lines);
        UpdateHighlight();
        RefreshSyncState();
    }

    /// <summary>Espacio fuera de la sincronización. Se ignora justo después de terminar una pasada.</summary>
    internal void TogglePlaybackFromKeyboard()
    {
        if (TickSource() < _spaceGuardUntil)
            return;

        if (TogglePlaybackCommand.CanExecute(null))
            TogglePlaybackCommand.Execute(null);
    }

    // ---- Borrar sincronización ----

    private bool CanClearSync() =>
        !IsSyncing && LyricsTiming.Count(_document.Project.Lines).SyncedWords > 0;

    [RelayCommand(CanExecute = nameof(CanClearSync))]
    private void ClearSync()
    {
        var lines = _document.Project.Lines;
        var synced = LyricsTiming.Count(lines).SyncedWords;
        if (synced == 0 || !_dialogs.Confirm(string.Format(Strings.ConfirmClearSync, synced)))
            return;

        if (LyricsTiming.ClearAll(lines) > 0)
            _document.MarkDirty();

        AfterClear();
        StatusText = Strings.StatusCleared;
    }

    [RelayCommand(CanExecute = nameof(CanClearSync))]
    private void ClearSyncFromPosition()
    {
        var lines = _document.Project.Lines;
        if (LyricsTiming.FindFirstEndingAfter(lines, HeardPositionMs()) is not { } first)
        {
            StatusText = Strings.StatusNothingToClear;
            return;
        }

        var text = WordText(first);
        var affected = CountSyncedFrom(lines, first);
        if (!_dialogs.Confirm(string.Format(Strings.ConfirmClearSyncFrom, text, affected)))
            return;

        if (LyricsTiming.ClearFrom(lines, first, CreateTimingOptions()) > 0)
            _document.MarkDirty();

        AfterClear();
        StatusText = string.Format(Strings.StatusClearedFrom, text, affected);
    }

    private void AfterClear()
    {
        Lyrics.RefreshStates(_document.Project.Lines);
        UpdateHighlight();
        RefreshSyncState();
    }

    private static int CountSyncedFrom(IReadOnlyList<LyricLine> lines, WordRef first)
    {
        var count = 0;
        for (var l = first.Line; l < lines.Count; l++)
        {
            for (var w = l == first.Line ? first.Word : 0; w < lines[l].Words.Count; w++)
            {
                if (lines[l].Words[w].StartMs is not null)
                    count++;
            }
        }

        return count;
    }

    // ---- Ajustes ----

    partial void OnLatencyCompensationMsChanged(int value)
    {
        _settings.LatencyCompensationMs = value;
        _settings.Clamp();
        if (_settings.LatencyCompensationMs != value)
        {
            // Fuera de rango: se vuelve a asignar el valor válido, que es el que se guarda.
            LatencyCompensationMs = _settings.LatencyCompensationMs;
            return;
        }

        UpdateSettings();
        UpdateHighlight();
    }

    partial void OnPhraseEndCapMsChanged(int value)
    {
        _settings.PhraseEndCapMs = value;
        _settings.Clamp();
        if (_settings.PhraseEndCapMs != value)
        {
            PhraseEndCapMs = _settings.PhraseEndCapMs;
            return;
        }

        UpdateSettings();
        RefreshSyncState();
    }
}
