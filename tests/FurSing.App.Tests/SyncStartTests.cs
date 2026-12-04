using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;

namespace FurSing.App.Tests;

public sealed class SyncStartTests : ViewModelTestBase
{
    [Fact]
    public async Task Start_on_a_fresh_sheet_seeks_to_the_start_and_plays()
    {
        await OpenAsync();

        Vm.StartSyncCommand.Execute(null);

        Assert.True(Vm.IsSyncing);
        Assert.True(Player.IsPlaying);
        Assert.Equal(TimeSpan.Zero, Player.Position);
        Assert.Contains("Play", Player.Calls);
        Assert.Equal(string.Format(Strings.StatusSyncing, "Hola"), Vm.StatusText);
    }

    [Fact]
    public async Task Start_resumes_a_few_seconds_before_the_last_synced_word()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));

        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromMilliseconds(8000), Player.Position);
        Assert.True(Player.IsPlaying);
    }

    [Fact]
    public async Task Start_pauses_a_playing_player_before_seeking()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.TogglePlaybackCommand.Execute(null);

        Vm.StartSyncCommand.Execute(null);

        var calls = Player.Calls;

        // Sin la pausa previa no habría ninguna llamada a Pause tras el Play del botón de reproducir.
        Assert.Contains("Pause", calls);
        Assert.True(calls.LastIndexOf("Pause") > calls.IndexOf("Play"));
        Assert.True(calls.LastIndexOf("Pause") < calls.LastIndexOf("SetPosition"));
        Assert.True(calls.LastIndexOf("SetPosition") < calls.LastIndexOf("Play"));
    }

    [Fact]
    public async Task Start_cannot_execute_without_audio_or_without_unsynced_words()
    {
        Assert.False(Vm.StartSyncCommand.CanExecute(null));

        await OpenAsync(synced: true);

        Assert.False(Vm.StartSyncCommand.CanExecute(null));
    }

    [Fact]
    public async Task Start_cannot_execute_while_the_audio_is_loading()
    {
        await OpenAsync();
        Assert.True(Vm.StartSyncCommand.CanExecute(null));

        Player.Hold();
        var load = Vm.ChooseAudioCommand;
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("b.mp3"));
        var task = load.ExecuteAsync(null);

        Assert.False(Vm.StartSyncCommand.CanExecute(null));

        Player.CompleteLoad();
        await task;
        Assert.True(Vm.StartSyncCommand.CanExecute(null));
    }

    [Fact]
    public async Task NoRoom_does_not_start_and_shows_the_hint_in_the_status()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1060);
            SetTimes(project, 1, 0, 1060, 2000);
            SetTimes(project, 1, 1, 2000, 2500);
        });
        var calls = Player.Calls.Count;

        Vm.StartSyncCommand.Execute(null);

        Assert.False(Vm.IsSyncing);
        Assert.DoesNotContain("Play", Player.Calls.Skip(calls));
        Assert.Equal(string.Format(Strings.SyncHintNoRoom, "mundo"), Vm.StatusText);
        Assert.Equal(Vm.StatusText, Vm.SyncHint);
    }

    [Fact]
    public async Task PastAudioEnd_does_not_start_and_shows_the_hint_in_the_status()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 59960, 60010));

        Vm.StartSyncCommand.Execute(null);

        Assert.False(Vm.IsSyncing);
        Assert.False(Player.IsPlaying);
        Assert.Equal(Strings.SyncHintPastAudioEnd, Vm.StatusText);
    }

    [Fact]
    public async Task A_play_failure_does_not_start_and_shows_an_error()
    {
        await OpenAsync();
        Player.PlayException = new InvalidOperationException("sin dispositivo");

        Vm.StartSyncCommand.Execute(null);

        Assert.False(Vm.IsSyncing);
        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.True(Vm.StartSyncCommand.CanExecute(null));
    }

    // ---- _cursorPlacedWhilePaused ----

    [Fact]
    public async Task Seeking_while_paused_then_starting_begins_at_the_cursor()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));

        Vm.PositionSeconds = 30;
        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(30), Player.Position);
    }

    [Fact]
    public async Task Seeking_while_paused_changes_the_hint()
    {
        await OpenAsync();
        Assert.Equal(string.Format(Strings.SyncHintFromStart, "Hola"), Vm.SyncHint);

        Vm.PositionSeconds = 30;

        Assert.Equal(string.Format(Strings.SyncHintFromCurrent, "Hola", "0:30"), Vm.SyncHint);
    }

    [Fact]
    public async Task Hint_announces_the_pre_roll_when_there_are_synced_words()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));

        Assert.Equal(string.Format(Strings.SyncHintFromPreRoll, "mundo", "0:08"), Vm.SyncHint);
    }

    [Fact]
    public async Task After_playback_started_the_cursor_is_no_longer_a_user_choice()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.PositionSeconds = 30;

        Vm.TogglePlaybackCommand.Execute(null);
        Vm.TogglePlaybackCommand.Execute(null);
        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    [Fact]
    public async Task After_a_sync_pass_stopped_the_cursor_is_no_longer_a_user_choice()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.PositionSeconds = 30;
        Vm.StartSyncCommand.Execute(null);
        Assert.Equal(TimeSpan.FromSeconds(30), Player.Position);
        Vm.StopSync(FurSing.App.ViewModels.SyncStopReason.UserStopped);

        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    [Fact]
    public async Task After_the_audio_ended_the_cursor_is_no_longer_a_user_choice()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.PositionSeconds = 30;

        Player.RaisePlaybackEnded();
        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    // ---- Progreso y etiquetas ----

    [Fact]
    public async Task Progress_and_button_label_follow_the_synced_words()
    {
        await OpenAsync();
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 0, 4), Vm.SyncProgressText);
        Assert.Equal(Strings.StartSync, Vm.StartSyncLabel);

        await OpenAsync(project => SetTimes(project, 0, 0, 1000, 1500));

        Assert.Equal(string.Format(Strings.SyncProgressFormat, 1, 4), Vm.SyncProgressText);
        Assert.Equal(Strings.ResumeSync, Vm.StartSyncLabel);
    }

    [Fact]
    public void Hint_explains_why_sync_cannot_start()
    {
        Assert.Equal(Strings.SyncHintNoAudio, Vm.SyncHint);
    }

    [Fact]
    public async Task Hint_without_lyrics_and_with_everything_synced()
    {
        await OpenAsync(project => project.Lines = []);
        Assert.Equal(Strings.SyncHintNoLyrics, Vm.SyncHint);

        await OpenAsync(synced: true);
        Assert.Equal(Strings.SyncHintAllSynced, Vm.SyncHint);
    }
}
