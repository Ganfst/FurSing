using System.Runtime.InteropServices;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;

namespace FurSing.App.Tests;

/// <summary>Fallos del dispositivo de salida durante saltos y reproducción, y estado del cursor puesto con el audio en pausa.</summary>
public sealed class PlaybackFailureTests : ViewModelTestBase
{
    private static Exception Create(Type type) => (Exception)Activator.CreateInstance(type)!;

    private void Mark(int milliseconds)
    {
        SetPosition(milliseconds);
        Vm.MarkWord(0);
    }

    // ---- Saltos que fallan ----

    [Theory]
    [InlineData(typeof(COMException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task A_failing_seek_when_undoing_a_mark_keeps_it_undone_and_stops_the_sync(Type exceptionType)
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 5000, 5500);
            SetTimes(project, 0, 1, 6000, 6500);
        });
        Vm.StartSyncCommand.Execute(null);
        SetPosition(20000);
        bool? syncingWhenShown = null;
        Dialogs.OnShowError = () => syncingWhenShown = Vm.IsSyncing;
        Player.PositionException = Create(exceptionType);

        Vm.UndoLastMark();

        Assert.Null(Word(0, 1).StartMs);
        Assert.Equal(5000, Word(0, 0).StartMs);
        Assert.True(Vm.Document.IsDirty);
        Assert.False(Vm.IsSyncing);
        Assert.False(Vm.IsPlaying);
        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(syncingWhenShown);
        Assert.Equal(string.Format(Strings.StatusSyncStopped, 1, 4), Vm.StatusText);
    }

    [Theory]
    [InlineData(typeof(COMException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task A_failing_slider_seek_during_sync_stops_it_keeps_the_marks_and_shows_the_error(Type exceptionType)
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);
        bool? syncingWhenShown = null;
        Dialogs.OnShowError = () => syncingWhenShown = Vm.IsSyncing;
        Player.PositionException = Create(exceptionType);

        Vm.PositionSeconds = 30;

        Assert.False(Vm.IsSyncing);
        Assert.False(Vm.IsPlaying);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(syncingWhenShown);
    }

    [Fact]
    public async Task A_failing_slider_seek_without_sync_shows_the_error_and_nothing_escapes()
    {
        await OpenAsync();
        Player.PositionException = new COMException();

        Vm.PositionSeconds = 30;

        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(Vm.IsPlaying);
        Assert.False(Vm.Document.IsDirty);
    }

    [Theory]
    [InlineData(typeof(COMException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task A_failing_seek_at_the_end_of_a_scrub_during_playback_shows_the_error(Type exceptionType)
    {
        await OpenAsync();
        Vm.TogglePlaybackCommand.Execute(null);
        Assert.True(Vm.IsPlaying);
        Vm.BeginScrub();
        Vm.PositionSeconds = 30;
        Player.PositionException = Create(exceptionType);

        Vm.EndScrub();

        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(Vm.IsPlaying);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Reproducir y guarda del espacio ----

    [Fact]
    public async Task A_play_failure_when_toggling_playback_shows_an_error_and_does_not_play()
    {
        await OpenAsync();
        Player.PlayException = new InvalidOperationException("sin dispositivo");

        Vm.TogglePlaybackCommand.Execute(null);

        Assert.Equal([Strings.PlaybackFailed], Dialogs.Errors);
        Assert.False(Vm.IsPlaying);
        Assert.False(Player.IsPlaying);
    }

    [Fact]
    public async Task Space_is_ignored_for_400_ms_after_the_audio_ended_during_sync_and_works_afterwards()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);

        Player.RaisePlaybackEnded();
        Assert.False(Vm.IsSyncing);

        Now += 399;
        Vm.TogglePlaybackFromKeyboard();
        Assert.False(Player.IsPlaying);

        Now += 1;
        Vm.TogglePlaybackFromKeyboard();
        Assert.True(Player.IsPlaying);
    }

    // ---- Cursor puesto con el audio en pausa ----

    [Fact]
    public async Task Seeking_while_playing_then_pausing_does_not_make_the_position_a_user_choice()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.TogglePlaybackCommand.Execute(null);
        Vm.PositionSeconds = 30;
        Vm.TogglePlaybackCommand.Execute(null);
        Assert.False(Player.IsPlaying);

        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    [Fact]
    public async Task Choosing_another_audio_after_seeking_while_paused_discards_the_cursor()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.PositionSeconds = 30;
        Dialogs.Confirmations.Enqueue(true);
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("b.mp3"));

        await Vm.ChooseAudioCommand.ExecuteAsync(null);
        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    [Fact]
    public async Task Opening_a_project_after_seeking_while_paused_discards_the_cursor()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.PositionSeconds = 30;

        await OpenAsync(project => SetTimes(project, 0, 0, 10000, 10500));
        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(TimeSpan.FromSeconds(8), Player.Position);
    }

    // ---- Comportamiento del reproductor falso, como el real ----

    [Fact]
    public async Task Replacing_the_audio_while_playing_leaves_the_viewmodel_and_the_player_stopped()
    {
        await OpenAsync();
        Vm.TogglePlaybackCommand.Execute(null);
        Assert.True(Player.IsPlaying);
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("b.mp3"));

        await Vm.ChooseAudioCommand.ExecuteAsync(null);

        Assert.False(Vm.IsPlaying);
        Assert.False(Player.IsPlaying);
        Assert.Equal("b.mp3", Vm.AudioFileName);
    }

    [Fact]
    public async Task When_the_audio_ends_the_position_goes_back_to_zero()
    {
        await OpenAsync();
        Vm.TogglePlaybackCommand.Execute(null);
        SetPosition(30000);
        Vm.OnTick();
        Assert.Equal(30, Vm.PositionSeconds);

        Player.RaisePlaybackEnded();

        Assert.Equal(TimeSpan.Zero, Player.Position);
        Assert.Equal(0, Vm.PositionSeconds);
        Assert.False(Vm.IsPlaying);
    }

    [Fact]
    public void Playing_without_audio_does_nothing()
    {
        Player.Play();

        Assert.False(Player.IsPlaying);
    }
}
