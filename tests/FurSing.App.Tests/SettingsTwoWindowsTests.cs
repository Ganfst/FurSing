using FurSing.App.Preview;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;
using FurSing.Core.Timing;

namespace FurSing.App.Tests;

/// <summary>Dos ventanas sobre el mismo archivo de ajustes: cada escritura aplica solo lo que su ventana cambió.</summary>
public sealed class SettingsTwoWindowsTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private MainViewModel Vm => _fixture.ViewModel;

    public void Dispose() => _fixture.Dispose();

    private AppSettings OnDisk() => AppSettingsStore.Load(_fixture.SettingsPath);

    /// <summary>Lo que haría otra ventana: cambia el archivo sin pasar por este viewmodel.</summary>
    private void OtherWindowWrites(Action<AppSettings> change)
    {
        var settings = OnDisk();
        change(settings);
        AppSettingsStore.Save(settings, _fixture.SettingsPath);
    }

    /// <summary>Una escritura por un motivo ajeno a los ajustes que cambió la otra ventana.</summary>
    private void WriteForAnotherReason() => Vm.HintsEnabled = !Vm.HintsEnabled;

    [Fact]
    public void Another_windows_values_survive_a_write_made_for_another_reason()
    {
        OtherWindowWrites(settings =>
        {
            settings.Theme = AppThemes.Dark;
            settings.AppIcon = AppIconIds.Ember;
            settings.LatencyCompensationMs = 120;
            settings.PhraseEndCapMs = TimingRules.MinPhraseEndCapMs + 100;
            settings.PreviewQuality = PreviewQualityIds.Quarter;
            settings.PreviewFps = 60;
        });
        var expected = OnDisk();

        WriteForAnotherReason();

        var written = OnDisk();
        Assert.Equal(expected.Theme, written.Theme);
        Assert.Equal(expected.AppIcon, written.AppIcon);
        Assert.Equal(120, written.LatencyCompensationMs);
        Assert.Equal(expected.PhraseEndCapMs, written.PhraseEndCapMs);
        Assert.Equal(PreviewQualityIds.Quarter, written.PreviewQuality);
        Assert.Equal(60, written.PreviewFps);
    }

    [Fact]
    public void This_window_adopts_what_the_other_window_changed()
    {
        OtherWindowWrites(settings =>
        {
            settings.Theme = AppThemes.Dark;
            settings.LatencyCompensationMs = 120;
            settings.PreviewQuality = PreviewQualityIds.Quarter;
            settings.PreviewFps = 60;
        });

        WriteForAnotherReason();

        Assert.Equal(AppThemes.Dark, Vm.AppTheme);
        Assert.Equal(AppThemes.Dark, _fixture.Appearance.Themes[^1]);
        Assert.Equal(120, Vm.LatencyCompensationMs);
        Assert.Equal(PreviewQuality.Quarter, Vm.PreviewQuality);
        Assert.Equal(60, Vm.PreviewFps);
    }

    [Fact]
    public void This_windows_own_changes_are_what_gets_written()
    {
        OtherWindowWrites(settings =>
        {
            settings.Theme = AppThemes.Dark;
            settings.LatencyCompensationMs = 120;
            settings.PhraseEndCapMs = TimingRules.MinPhraseEndCapMs + 100;
            settings.PreviewQuality = PreviewQualityIds.Quarter;
            settings.PreviewFps = 60;
        });

        Vm.ChangeTheme(AppThemes.Light);
        Vm.LatencyCompensationMs = 40;
        Vm.PhraseEndCapMs = TimingRules.MinPhraseEndCapMs + 200;
        Vm.PreviewQuality = PreviewQuality.Half;
        Vm.PreviewFps = 15;

        var written = OnDisk();
        Assert.Equal(AppThemes.Light, written.Theme);
        Assert.Equal(40, written.LatencyCompensationMs);
        Assert.Equal(TimingRules.MinPhraseEndCapMs + 200, written.PhraseEndCapMs);
        Assert.Equal(PreviewQualityIds.Half, written.PreviewQuality);
        Assert.Equal(15, written.PreviewFps);
    }

    [Fact]
    public void A_change_of_one_field_keeps_the_other_windows_other_fields()
    {
        OtherWindowWrites(settings =>
        {
            settings.Theme = AppThemes.Dark;
            settings.LatencyCompensationMs = 120;
        });

        Vm.PreviewFps = 15;

        var written = OnDisk();
        Assert.Equal(15, written.PreviewFps);
        Assert.Equal(AppThemes.Dark, written.Theme);
        Assert.Equal(120, written.LatencyCompensationMs);
    }

    [Fact]
    public void An_unreadable_file_gets_this_windows_values_and_not_the_defaults()
    {
        Vm.LatencyCompensationMs = 40;
        File.WriteAllText(_fixture.SettingsPath, "{ no es json");

        WriteForAnotherReason();

        Assert.Equal(40, OnDisk().LatencyCompensationMs);
    }
}
