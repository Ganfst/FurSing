using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

public sealed class SettingsTests : ViewModelTestBase
{
    private string SettingsPath => Path.Combine(Fixture.Folder, "settings.json");

    [Fact]
    public void Settings_are_loaded_from_the_file_given_to_the_constructor()
    {
        var path = Fixture.CreateFile("otros\\ajustes.json", "{ \"latencyCompensationMs\": 120, \"phraseEndCapMs\": 2500 }");

        using var vm = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), path);

        Assert.Equal(120, vm.LatencyCompensationMs);
        Assert.Equal(2500, vm.PhraseEndCapMs);
    }

    [Fact]
    public void Missing_settings_use_the_defaults_and_nothing_is_written()
    {
        Assert.Equal(0, Vm.LatencyCompensationMs);
        Assert.Equal(1500, Vm.PhraseEndCapMs);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void A_change_is_written_to_the_settings_file()
    {
        Vm.LatencyCompensationMs = 250;
        Vm.PhraseEndCapMs = 2000;

        var saved = AppSettingsStore.Load(SettingsPath);
        Assert.Equal(250, saved.LatencyCompensationMs);
        Assert.Equal(2000, saved.PhraseEndCapMs);
    }

    [Fact]
    public void Out_of_range_values_are_clamped_and_the_clamped_value_is_written()
    {
        Vm.LatencyCompensationMs = 5000;
        Assert.Equal(1000, Vm.LatencyCompensationMs);

        Vm.LatencyCompensationMs = -20;
        Assert.Equal(0, Vm.LatencyCompensationMs);

        Vm.PhraseEndCapMs = 50;
        Assert.Equal(300, Vm.PhraseEndCapMs);

        Vm.PhraseEndCapMs = 99999;
        Assert.Equal(10000, Vm.PhraseEndCapMs);
        Assert.Equal(10000, AppSettingsStore.Load(SettingsPath).PhraseEndCapMs);
    }

    [Fact]
    public void A_failing_save_reports_it_and_the_value_still_applies()
    {
        var blocker = Fixture.CreateFile("bloqueo.txt");
        using var vm = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), Path.Combine(blocker, "settings.json"));

        vm.LatencyCompensationMs = 200;

        Assert.Equal(Strings.StatusSettingsSaveFailed, vm.StatusText);
        Assert.Equal(200, vm.LatencyCompensationMs);
    }

    [Fact]
    public async Task Changing_the_settings_never_marks_the_project_dirty()
    {
        await OpenAsync(synced: true);

        Vm.LatencyCompensationMs = 250;
        Vm.PhraseEndCapMs = 2000;

        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Playing_pausing_and_stopping_a_sync_pass_without_marks_never_marks_the_project_dirty()
    {
        await OpenAsync();

        Vm.TogglePlaybackCommand.Execute(null);
        Vm.TogglePlaybackCommand.Execute(null);
        Assert.False(Vm.Document.IsDirty);

        Vm.StartSyncCommand.Execute(null);
        Vm.StopSync(SyncStopReason.UserStopped);

        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task The_phrase_cap_applies_to_the_next_marks()
    {
        await OpenAsync();
        Vm.PhraseEndCapMs = 500;
        Vm.StartSyncCommand.Execute(null);

        SetPosition(1000);
        Vm.MarkWord(0);

        // "mundo" es la última palabra de su frase: su final es el inicio más el límite.
        SetPosition(1500);
        Vm.MarkWord(0);
        Assert.Equal(2000, Word(0, 1).EndMs);
    }

    // ---- Resaltado y compensación de latencia ----

    [Fact]
    public async Task Highlight_follows_the_player_position()
    {
        await OpenAsync(synced: true);

        SetPosition(1700);
        Vm.OnTick();

        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[1].State);

        SetPosition(5000);
        Vm.OnTick();

        Assert.Equal(LyricWordState.Synced, Vm.Lyrics.Lines[0].Words[1].State);
    }

    [Fact]
    public async Task Highlight_uses_the_heard_position_when_there_is_latency_compensation()
    {
        await OpenAsync(synced: true);
        Vm.LatencyCompensationMs = 300;

        // El reproductor va por 1700 ms pero se está oyendo lo de 1400 ms: sigue sonando "Hola".
        SetPosition(1700);
        Vm.OnTick();

        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[0].State);
        Assert.Equal(LyricWordState.Synced, Vm.Lyrics.Lines[0].Words[1].State);
        Assert.Equal(1.7, Vm.PositionSeconds, 3);
    }

    [Fact]
    public async Task Highlight_updates_after_a_seek()
    {
        await OpenAsync(synced: true);

        Vm.PositionSeconds = 2.2;

        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[1].Words[0].State);
        Assert.Equal(1, Vm.Lyrics.FocusLineIndex);
    }

    [Fact]
    public async Task Changing_the_latency_refreshes_the_highlight()
    {
        await OpenAsync(synced: true);
        SetPosition(1700);
        Vm.OnTick();
        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[1].State);

        Vm.LatencyCompensationMs = 300;

        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[0].Words[0].State);
    }
}
