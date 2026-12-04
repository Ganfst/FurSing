using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class SyncMarkTests : ViewModelTestBase
{
    private void Mark(int milliseconds, int queueDelayMs = 0)
    {
        SetPosition(milliseconds);
        Vm.MarkWord(queueDelayMs);
    }

    // ---- Marca aceptada ----

    [Fact]
    public async Task An_accepted_mark_sets_the_word_and_marks_the_project_dirty()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Assert.False(Vm.Document.IsDirty);

        Mark(1000);

        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.True(Vm.Document.IsDirty);
        Assert.True(Vm.IsSyncing);
    }

    [Fact]
    public async Task An_accepted_mark_updates_states_progress_and_status()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);

        Mark(1000);

        // El audio está justo en la marca: la palabra recién marcada es la que suena.
        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[0].State);
        Assert.Equal(LyricWordState.Next, Vm.Lyrics.Lines[0].Words[1].State);
        Assert.Equal(LyricWordState.Pending, Vm.Lyrics.Lines[1].Words[0].State);
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 1, 4), Vm.SyncProgressText);
        Assert.Equal(string.Format(Strings.StatusSyncing, "mundo"), Vm.StatusText);
        Assert.Equal(Strings.ResumeSync, Vm.StartSyncLabel);
    }

    [Fact]
    public async Task The_queue_delay_and_the_latency_are_subtracted_from_the_mark()
    {
        await OpenAsync();
        Vm.LatencyCompensationMs = 100;
        Vm.StartSyncCommand.Execute(null);

        Mark(1000, queueDelayMs: 30);

        Assert.Equal(870, Word(0, 0).StartMs);
    }

    // ---- Marcas rechazadas ----

    [Fact]
    public async Task A_mark_too_close_to_the_previous_word_is_rejected_with_a_status()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.StartSyncCommand.Execute(null);

        Mark(10020);

        Assert.Null(Word(0, 1).StartMs);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.StatusMarkTooEarly, "Hola", "mundo"), Vm.StatusText);
        Assert.True(Vm.IsSyncing);
    }

    [Fact]
    public async Task A_mark_too_close_to_the_next_synced_word_is_rejected_with_a_status()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1500);
            SetTimes(project, 1, 0, 1500, 2000);
            SetTimes(project, 1, 1, 2000, 2500);
        });
        Vm.StartSyncCommand.Execute(null);

        Mark(1480);

        Assert.Null(Word(0, 1).StartMs);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.StatusMarkTooLate, "mundo"), Vm.StatusText);
    }

    [Fact]
    public async Task A_mark_past_the_end_of_the_audio_is_rejected_with_a_status()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);

        Mark(59990);

        Assert.Null(Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusMarkPastEnd, Vm.StatusText);
    }

    [Fact]
    public async Task A_mark_is_ignored_when_the_player_is_not_playing()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Player.Pause();

        Mark(1000);

        Assert.Null(Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_mark_is_ignored_when_not_syncing()
    {
        await OpenAsync();
        Player.Play();

        Mark(1000);

        Assert.Null(Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Final de la pasada ----

    private async Task CompleteAsync()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);
        Mark(1500);
        Mark(2000);
        Mark(2500);
    }

    [Fact]
    public async Task Marking_the_last_word_completes_the_pass_and_leaves_the_audio_playing()
    {
        await CompleteAsync();

        Assert.False(Vm.IsSyncing);
        Assert.True(Player.IsPlaying);
        Assert.True(Vm.IsPlaying);
        Assert.Equal(string.Format(Strings.StatusSyncCompleted, 4), Vm.StatusText);
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 4, 4), Vm.SyncProgressText);
    }

    [Fact]
    public async Task Space_is_ignored_for_400_ms_after_completing_and_works_afterwards()
    {
        await CompleteAsync();

        Now += 399;
        Vm.TogglePlaybackFromKeyboard();
        Assert.True(Player.IsPlaying);

        Now += 1;
        Vm.TogglePlaybackFromKeyboard();
        Assert.False(Player.IsPlaying);
    }

    [Fact]
    public async Task Space_works_immediately_after_a_pass_stopped_by_the_user()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Vm.StopSync(SyncStopReason.UserStopped);

        Vm.TogglePlaybackFromKeyboard();

        Assert.True(Player.IsPlaying);
    }

    // ---- Detener ----

    [Fact]
    public async Task Escape_pauses_keeps_the_marks_and_reports_the_progress()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);

        Vm.StopSync(SyncStopReason.UserStopped);

        Assert.False(Vm.IsSyncing);
        Assert.False(Player.IsPlaying);
        Assert.False(Vm.IsPlaying);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Equal(string.Format(Strings.StatusSyncStopped, 1, 4), Vm.StatusText);
    }

    [Fact]
    public async Task Stopping_twice_is_harmless()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Vm.StopSync(SyncStopReason.UserStopped);
        var status = Vm.StatusText;

        Vm.StopSync(SyncStopReason.WindowDeactivated);

        Assert.Equal(status, Vm.StatusText);
    }

    [Fact]
    public async Task Deactivating_the_window_pauses_and_reports_it()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);

        Vm.StopSync(SyncStopReason.WindowDeactivated);

        Assert.False(Vm.IsSyncing);
        Assert.False(Player.IsPlaying);
        Assert.Equal(string.Format(Strings.StatusFocusLost, 1, 4), Vm.StatusText);
    }

    [Fact]
    public async Task Closing_stop_pauses_without_changing_the_status()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        var status = Vm.StatusText;

        Vm.StopSync(SyncStopReason.Closing);

        Assert.False(Player.IsPlaying);
        Assert.Equal(status, Vm.StatusText);
    }

    [Fact]
    public async Task The_tick_passing_a_hole_stops_the_pass_and_pauses()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1500);
            SetTimes(project, 1, 0, 1500, 2000);
            SetTimes(project, 1, 1, 2000, 2500);
        });
        Vm.StartSyncCommand.Execute(null);

        SetPosition(1400);
        Vm.OnTick();
        Assert.True(Vm.IsSyncing);

        SetPosition(1460);
        Vm.OnTick();

        Assert.False(Vm.IsSyncing);
        Assert.False(Player.IsPlaying);
        Assert.Equal(Strings.StatusReachedMarkedWord, Vm.StatusText);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Space_is_ignored_for_400_ms_after_reaching_a_marked_word()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1500);
            SetTimes(project, 1, 0, 1500, 2000);
            SetTimes(project, 1, 1, 2000, 2500);
        });
        Vm.StartSyncCommand.Execute(null);
        SetPosition(1460);
        Vm.OnTick();

        Now += 399;
        Vm.TogglePlaybackFromKeyboard();
        Assert.False(Player.IsPlaying);

        Now += 1;
        Vm.TogglePlaybackFromKeyboard();
        Assert.True(Player.IsPlaying);
    }

    [Fact]
    public async Task The_audio_ending_during_sync_stops_it_without_an_error_box()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);

        Player.RaisePlaybackEnded();

        Assert.False(Vm.IsSyncing);
        Assert.False(Vm.IsPlaying);
        Assert.Equal(string.Format(Strings.StatusAudioEnded, 3), Vm.StatusText);
        Assert.Empty(Dialogs.Errors);
        Assert.Equal(1000, Word(0, 0).StartMs);
    }

    [Fact]
    public async Task A_playback_failure_during_sync_stops_it_before_showing_the_error()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        bool? syncingWhenShown = null;
        Dialogs.OnShowError = () => syncingWhenShown = Vm.IsSyncing;

        Player.RaisePlaybackFailed();

        Assert.False(Vm.IsSyncing);
        Assert.False(Vm.IsPlaying);
        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(syncingWhenShown);
    }

    // ---- Deshacer ----

    [Fact]
    public async Task Undo_unmarks_the_last_word_rewinds_and_marks_dirty()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 5000, 5500);
            SetTimes(project, 0, 1, 6000, 6500);
        });
        Vm.StartSyncCommand.Execute(null);
        SetPosition(20000);

        Vm.UndoLastMark();

        Assert.Null(Word(0, 1).StartMs);
        Assert.Equal(5000, Word(0, 0).StartMs);
        Assert.Equal(TimeSpan.FromMilliseconds(4000), Player.Position);
        Assert.True(Vm.Document.IsDirty);
        Assert.True(Vm.IsSyncing);
        Assert.True(Player.IsPlaying);
        Assert.Equal(string.Format(Strings.StatusMarkUndone, "mundo"), Vm.StatusText);
        Assert.Equal(LyricWordState.Next, Vm.Lyrics.Lines[0].Words[1].State);
    }

    [Fact]
    public async Task Undo_with_nothing_before_the_cursor_only_reports_it()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);

        Vm.UndoLastMark();

        Assert.Equal(Strings.StatusNothingToUndo, Vm.StatusText);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Undo_does_nothing_when_not_syncing()
    {
        await OpenAsync(synced: true);

        Vm.UndoLastMark();

        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }
}
