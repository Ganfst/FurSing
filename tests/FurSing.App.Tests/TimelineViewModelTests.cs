using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Timing;

namespace FurSing.App.Tests;

/// <summary>Lo que el viewmodel ofrece a la línea de tiempo y lo que hace cuando ella se lo pide.</summary>
public class TimelineViewModelTests : ViewModelTestBase
{
    [Fact]
    public async Task An_opened_project_gives_the_timeline_its_lines_waveform_and_duration()
    {
        await OpenAsync(synced: true);

        Assert.Same(Vm.Document.Project.Lines, Vm.TimelineLines);
        Assert.Same(Player.Waveform, Vm.Waveform);
        Assert.NotNull(Vm.Waveform);
        Assert.Equal(60_000, Vm.TimelineDurationMs);
    }

    [Fact]
    public async Task A_new_project_makes_the_timeline_drop_the_old_lines()
    {
        await OpenAsync(synced: true);
        var oldLines = Vm.TimelineLines;
        var changed = new List<string?>();
        Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Vm.NewCommand.Execute(null);

        Assert.NotSame(oldLines, Vm.TimelineLines);
        Assert.Empty(Vm.TimelineLines);
        Assert.Contains(nameof(MainViewModel.TimelineLines), changed);
        Assert.Contains(nameof(MainViewModel.Waveform), changed);
        Assert.Null(Vm.Waveform);
        Assert.Equal(0, Vm.TimelineDurationMs);
    }

    [Fact]
    public async Task Every_change_of_the_timings_bumps_the_version_the_timeline_watches()
    {
        await OpenAsync();
        var version = Vm.TimingVersion;

        Vm.StartSyncCommand.Execute(null);
        SetPosition(1000);
        Vm.MarkWord(0);
        Assert.True(Vm.TimingVersion > version, "una marca");
        version = Vm.TimingVersion;

        Vm.UndoLastMark();
        Assert.True(Vm.TimingVersion > version, "deshacer");
        version = Vm.TimingVersion;

        SetPosition(1000);
        Vm.MarkWord(0);
        Vm.StopSync(SyncStopReason.UserStopped);
        version = Vm.TimingVersion;

        Dialogs.Confirmations.Enqueue(true);
        Vm.ClearSyncCommand.Execute(null);
        Assert.True(Vm.TimingVersion > version, "limpiar");
    }

    [Fact]
    public async Task An_edit_from_the_timeline_marks_the_project_dirty_and_refreshes_the_lyrics()
    {
        await OpenAsync(synced: true);
        Assert.False(Vm.Document.IsDirty);
        var version = Vm.TimingVersion;

        // La línea de tiempo cambia los tiempos y después avisa.
        TimingEdit.MoveStart(Vm.Document.Project.Lines, new WordRef(0, 1), 1300);
        Vm.OnTimelineEdited();

        Assert.True(Vm.Document.IsDirty);
        Assert.StartsWith("*", Vm.WindowTitle);
        Assert.True(Vm.TimingVersion > version);
        Assert.Equal(1300, Word(0, 1).StartMs);
        Assert.Equal(1300, Word(0, 0).EndMs);
    }

    [Fact]
    public async Task A_click_on_the_timeline_seeks_like_the_position_bar()
    {
        await OpenAsync(synced: true);

        Vm.SeekFromTimeline(2200);

        Assert.Equal(TimeSpan.FromMilliseconds(2200), Player.PositionSets[^1]);
        Assert.Equal(2200, Vm.PlayheadMs);
        Assert.Equal(2.2, Vm.PositionSeconds, 6);
        Assert.Equal(LyricWordState.Singing, Vm.Lyrics.Lines[1].Words[0].State);   // «adiós»: 2000-2500
    }

    [Fact]
    public async Task A_seek_past_the_end_stops_at_the_end()
    {
        await OpenAsync(synced: true);

        Vm.SeekFromTimeline(999_999);

        Assert.Equal(TimeSpan.FromMilliseconds(60_000), Player.PositionSets[^1]);
    }

    [Fact]
    public async Task The_timeline_cannot_seek_or_edit_while_syncing()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        var seeks = Player.PositionSets.Count;
        var dirty = Vm.Document.IsDirty;

        Vm.SeekFromTimeline(5000);
        Vm.OnTimelineEdited();

        Assert.Equal(seeks, Player.PositionSets.Count);
        Assert.Equal(dirty, Vm.Document.IsDirty);
    }

    [Fact]
    public void Without_audio_a_click_on_the_timeline_does_nothing()
    {
        Vm.SeekFromTimeline(5000);

        Assert.Empty(Player.PositionSets);
        Assert.Equal(0, Vm.PlayheadMs);
    }

    [Fact]
    public async Task The_playhead_is_the_position_the_user_hears()
    {
        await OpenAsync(synced: true);
        Vm.LatencyCompensationMs = 150;

        SetPosition(2000);
        Vm.OnTick();

        Assert.Equal(1850, Vm.PlayheadMs);
    }
}
