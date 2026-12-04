using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class SyncClearAndLockTests : ViewModelTestBase
{
    // ---- Borrar toda la sincronización ----

    [Fact]
    public async Task Clear_all_with_confirmation_clears_every_word_and_marks_dirty()
    {
        await OpenAsync(synced: true);
        Dialogs.Confirmations.Enqueue(true);

        Vm.ClearSyncCommand.Execute(null);

        Assert.All(Vm.Document.Project.Lines.SelectMany(line => line.Words), word => Assert.Null(word.StartMs));
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusCleared, Vm.StatusText);
        Assert.Equal(string.Format(Strings.ConfirmClearSync, 4), Dialogs.ConfirmMessages.Single());
        Assert.Equal(LyricWordState.Next, Vm.Lyrics.Lines[0].Words[0].State);
        Assert.Equal(Strings.StartSync, Vm.StartSyncLabel);
    }

    [Fact]
    public async Task Clear_all_declined_changes_nothing()
    {
        await OpenAsync(synced: true);
        Dialogs.Confirmations.Enqueue(false);

        Vm.ClearSyncCommand.Execute(null);

        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Clear_all_cannot_execute_when_nothing_is_synced()
    {
        await OpenAsync();

        Assert.False(Vm.ClearSyncCommand.CanExecute(null));
        Assert.False(Vm.ClearSyncFromPositionCommand.CanExecute(null));
    }

    // ---- Borrar desde la posición ----

    [Fact]
    public async Task Clear_from_position_clears_from_the_word_being_heard()
    {
        await OpenAsync(synced: true);
        SetPosition(1700);
        Dialogs.Confirmations.Enqueue(true);

        Vm.ClearSyncFromPositionCommand.Execute(null);

        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Null(Word(0, 1).StartMs);
        Assert.Null(Word(1, 0).StartMs);
        Assert.Null(Word(1, 1).StartMs);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.ConfirmClearSyncFrom, "mundo", 3), Dialogs.ConfirmMessages.Single());
        Assert.Equal(string.Format(Strings.StatusClearedFrom, "mundo", 3), Vm.StatusText);
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 1, 4), Vm.SyncProgressText);
    }

    [Fact]
    public async Task Clear_from_position_uses_the_heard_position_with_latency()
    {
        await OpenAsync(synced: true);
        Vm.LatencyCompensationMs = 400;
        SetPosition(1700);
        Dialogs.Confirmations.Enqueue(true);

        Vm.ClearSyncFromPositionCommand.Execute(null);

        // Se oye 1300: suena "Hola" (1000-1500), así que se borra desde ella.
        Assert.Null(Word(0, 0).StartMs);
        Assert.Equal(string.Format(Strings.StatusClearedFrom, "Hola", 4), Vm.StatusText);
    }

    [Fact]
    public async Task Clear_from_position_declined_changes_nothing()
    {
        await OpenAsync(synced: true);
        SetPosition(1700);
        Dialogs.Confirmations.Enqueue(false);

        Vm.ClearSyncFromPositionCommand.Execute(null);

        Assert.Equal(1500, Word(0, 1).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Clear_from_position_with_nothing_after_it_only_reports_it()
    {
        await OpenAsync(synced: true);
        SetPosition(10000);

        Vm.ClearSyncFromPositionCommand.Execute(null);

        Assert.Equal(Strings.StatusNothingToClear, Vm.StatusText);
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Bloqueos mientras se sincroniza ----

    private async Task StartSyncingWithAMarkAsync()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        SetPosition(1000);
        Vm.MarkWord(0);
        Assert.True(Vm.IsSyncing);
    }

    [Fact]
    public async Task Every_locked_command_cannot_execute_while_syncing()
    {
        await OpenAsync();
        SetPosition(1000);
        Vm.StartSyncCommand.Execute(null);
        SetPosition(1000);
        Vm.MarkWord(0);

        Assert.False(Vm.NewCommand.CanExecute(null));
        Assert.False(Vm.OpenCommand.CanExecute(null));
        Assert.False(Vm.SaveCommand.CanExecute(null));
        Assert.False(Vm.SaveAsCommand.CanExecute(null));
        Assert.False(Vm.ChooseAudioCommand.CanExecute(null));
        Assert.False(Vm.EditLyricsCommand.CanExecute(null));
        Assert.False(Vm.TogglePlaybackCommand.CanExecute(null));
        Assert.False(Vm.StartSyncCommand.CanExecute(null));
        Assert.False(Vm.ClearSyncCommand.CanExecute(null));
        Assert.False(Vm.ClearSyncFromPositionCommand.CanExecute(null));
        Assert.False(Vm.IsNotSyncing);
    }

    [Fact]
    public async Task The_locked_commands_work_again_after_stopping()
    {
        await StartSyncingWithAMarkAsync();

        Vm.StopSync(SyncStopReason.UserStopped);

        Assert.True(Vm.NewCommand.CanExecute(null));
        Assert.True(Vm.OpenCommand.CanExecute(null));
        Assert.True(Vm.SaveCommand.CanExecute(null));
        Assert.True(Vm.SaveAsCommand.CanExecute(null));
        Assert.True(Vm.ChooseAudioCommand.CanExecute(null));
        Assert.True(Vm.EditLyricsCommand.CanExecute(null));
        Assert.True(Vm.TogglePlaybackCommand.CanExecute(null));
        Assert.True(Vm.StartSyncCommand.CanExecute(null));
        Assert.True(Vm.ClearSyncCommand.CanExecute(null));
        Assert.True(Vm.ClearSyncFromPositionCommand.CanExecute(null));
        Assert.True(Vm.IsNotSyncing);
    }

    [Fact]
    public async Task Opening_files_does_nothing_while_syncing()
    {
        await StartSyncingWithAMarkAsync();
        var loads = Player.LoadRequests.Count;

        await Vm.OpenFilesAsync([Fixture.CreateFile("b.mp3"), Fixture.CreateFile("otra.fursing")]);

        Assert.Equal(loads, Player.LoadRequests.Count);
        Assert.True(Vm.IsSyncing);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task New_and_open_do_nothing_while_syncing()
    {
        await StartSyncingWithAMarkAsync();

        Vm.NewProject();
        await Vm.OpenProjectAsync(Fixture.CreateFile("otro.fursing"));

        Assert.True(Vm.IsSyncing);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Empty(Dialogs.SaveChangesAsked);
    }

    [Fact]
    public async Task ConfirmClose_stops_the_sync_first_and_keeps_the_marks()
    {
        await StartSyncingWithAMarkAsync();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        var canClose = Vm.ConfirmClose();

        Assert.True(canClose);
        Assert.False(Vm.IsSyncing);
        Assert.False(Player.IsPlaying);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Single(Dialogs.SaveChangesAsked);
    }

    [Fact]
    public async Task Cancelling_the_close_leaves_the_sync_stopped()
    {
        await StartSyncingWithAMarkAsync();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        Assert.False(Vm.ConfirmClose());
        Assert.False(Vm.IsSyncing);
    }

    [Fact]
    public async Task Highlight_follows_the_heard_position_when_not_syncing()
    {
        await OpenAsync(synced: true);
        SetPosition(1200);

        Vm.OnTick();

        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[0].State);
        Assert.Equal(0, Vm.Lyrics.FocusLineIndex);
    }

    [Fact]
    public async Task During_a_real_sync_the_focus_follows_the_next_word_and_not_the_one_that_sounds()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        SetPosition(1000);
        Vm.MarkWord(0);

        // "Hola" suena en la frase 0 y la palabra siguiente, "mundo", sigue en la 0.
        Assert.Equal(0, Vm.Lyrics.FocusLineIndex);

        SetPosition(1500);
        Vm.MarkWord(0);

        // Con "mundo" marcada el audio sigue en la frase 0, pero la palabra por marcar es de la frase 1.
        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[1].State);
        Assert.Equal(1, Vm.Lyrics.FocusLineIndex);
    }

    [Fact]
    public async Task The_focus_goes_back_to_the_sounding_word_when_the_sync_stops()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        SetPosition(1000);
        Vm.MarkWord(0);
        SetPosition(1500);
        Vm.MarkWord(0);
        Assert.Equal(1, Vm.Lyrics.FocusLineIndex);

        Vm.StopSync(SyncStopReason.UserStopped);

        Assert.Equal(0, Vm.Lyrics.FocusLineIndex);
    }
}
