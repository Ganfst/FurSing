using FurSing.App.Preview;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

public sealed class PreviewViewModelTests : ViewModelTestBase
{
    private string SettingsPath => Path.Combine(Fixture.Folder, "settings.json");

    [Fact]
    public void Defaults_are_original_and_30_and_nothing_is_written_on_load()
    {
        Assert.Equal(PreviewQuality.Original, Vm.PreviewQuality);
        Assert.Equal(30, Vm.PreviewFps);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void Option_lists_hold_every_choice_with_its_text()
    {
        Assert.Equal([PreviewQuality.Original, PreviewQuality.Half, PreviewQuality.Quarter], Vm.PreviewQualities.Select(o => o.Value));
        Assert.Equal(["Original", "Mitad", "Cuarto"], Vm.PreviewQualities.Select(o => o.Label));
        Assert.Equal([15, 24, 30, 60], Vm.PreviewFpsOptions.Select(o => o.Value));
        Assert.Equal(["15 fps", "24 fps", "30 fps", "60 fps"], Vm.PreviewFpsOptions.Select(o => o.Label));
    }

    [Fact]
    public void Both_settings_are_written_and_loaded_at_start()
    {
        Vm.PreviewQuality = PreviewQuality.Quarter;
        Vm.PreviewFps = 60;

        var saved = AppSettingsStore.Load(SettingsPath);
        Assert.Equal("quarter", saved.PreviewQuality);
        Assert.Equal(60, saved.PreviewFps);

        using var again = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), SettingsPath);
        Assert.Equal(PreviewQuality.Quarter, again.PreviewQuality);
        Assert.Equal(60, again.PreviewFps);
    }

    [Fact]
    public void Half_round_trips()
    {
        Vm.PreviewQuality = PreviewQuality.Half;
        Assert.Equal("half", AppSettingsStore.Load(SettingsPath).PreviewQuality);
    }

    [Fact]
    public void A_rate_that_is_not_offered_is_repaired_and_the_repair_is_written()
    {
        Vm.PreviewFps = 25;
        Assert.Equal(30, Vm.PreviewFps);
        Assert.Equal(30, AppSettingsStore.Load(SettingsPath).PreviewFps);
    }

    [Fact]
    public void Invalid_stored_values_load_as_the_defaults()
    {
        var path = Fixture.CreateFile("otros\\ajustes.json", "{ \"previewQuality\": \"huge\", \"previewFps\": 7 }");
        using var vm = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), path);
        Assert.Equal(PreviewQuality.Original, vm.PreviewQuality);
        Assert.Equal(30, vm.PreviewFps);
    }

    [Fact]
    public void Changing_the_preview_does_not_mark_the_document()
    {
        Vm.PreviewQuality = PreviewQuality.Half;
        Vm.PreviewFps = 15;
        Assert.DoesNotContain("*", Vm.WindowTitle);
    }

    [Fact]
    public void Clock_in_pause_is_the_published_position_with_the_same_latency_compensation()
    {
        Vm.LatencyCompensationMs = 100;
        Player.Position = TimeSpan.FromMilliseconds(5000);

        Assert.Equal(4900, Vm.PreviewClock());
    }

    [Fact]
    public void Clock_follows_the_player_after_a_seek_while_paused()
    {
        Player.Position = TimeSpan.FromMilliseconds(5000);
        Assert.Equal(5000, Vm.PreviewClock());
        Player.Position = TimeSpan.FromMilliseconds(1200);
        Assert.Equal(1200, Vm.PreviewClock());
    }

    [Fact]
    public void Texts_exist()
    {
        Assert.Equal("Mitad", Strings.PreviewQualityHalf);
        Assert.Equal("60 fps", Strings.PreviewFps60);
    }
}
