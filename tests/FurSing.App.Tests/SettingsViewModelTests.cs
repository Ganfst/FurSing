using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

/// <summary>La ventana de Ajustes: tema, icono, sincronía y sugerencias, todo aplicado y guardado en el acto.</summary>
public sealed class SettingsViewModelTests : ViewModelTestBase
{
    private SettingsViewModel OpenSettings()
    {
        Vm.OpenSettingsCommand.Execute(null);
        return Dialogs.SettingsShown.Single();
    }

    private AppSettings Saved => AppSettingsStore.Load(Fixture.SettingsPath);

    [Fact]
    public void The_command_shows_the_settings_dialog_once()
    {
        var settings = OpenSettings();

        Assert.NotNull(settings);
        Assert.Single(Dialogs.SettingsShown);
    }

    [Fact]
    public async Task The_command_is_blocked_while_syncing()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);

        Assert.False(Vm.OpenSettingsCommand.CanExecute(null));
    }

    [Fact]
    public void A_new_view_model_applies_the_saved_theme_and_icon_before_any_window()
    {
        Assert.Equal(["system"], Fixture.Appearance.Themes);
        Assert.Equal(["violet"], Fixture.Appearance.Icons);
    }

    [Fact]
    public void Saved_values_are_applied_at_start_and_shown_in_the_options()
    {
        var path = Path.Combine(Fixture.Folder, "otros.json");
        AppSettingsStore.Save(new AppSettings { Theme = "dark", AppIcon = "ember" }, path);
        var appearance = new FakeAppearance();
        using var vm = new MainViewModel(Dialogs, new FakeAudioPlayer(), path, appearance: appearance);

        Assert.Equal(["dark"], appearance.Themes);
        Assert.Equal(["ember"], appearance.Icons);

        var settings = new SettingsViewModel(vm);
        Assert.Equal("dark", settings.SelectedTheme.Value);
        Assert.Equal("ember", settings.SelectedIcon.Id);
        Assert.True(settings.SelectedIcon.IsSelected);
    }

    [Fact]
    public void The_themes_are_system_light_and_dark_with_their_names()
    {
        var settings = OpenSettings();

        Assert.Equal(["system", "light", "dark"], settings.Themes.Select(theme => theme.Value));
        Assert.Equal([Strings.ThemeSystem, Strings.ThemeLight, Strings.ThemeDark], settings.Themes.Select(theme => theme.Label));
        Assert.Equal("system", settings.SelectedTheme.Value);
    }

    [Fact]
    public void Choosing_a_theme_applies_it_and_saves_it_at_once()
    {
        var settings = OpenSettings();

        settings.SelectedTheme = settings.Themes.Single(theme => theme.Value == "light");

        Assert.Equal("light", Fixture.Appearance.Themes[^1]);
        Assert.Equal("light", Vm.AppTheme);
        Assert.Equal("light", Saved.Theme);
    }

    [Fact]
    public void Choosing_the_same_theme_applies_nothing_again()
    {
        var settings = OpenSettings();
        var calls = Fixture.Appearance.Themes.Count;

        settings.SelectedTheme = settings.Themes[0];

        Assert.Equal(calls, Fixture.Appearance.Themes.Count);
    }

    [Fact]
    public void The_six_icons_have_ids_names_and_a_preview()
    {
        var settings = OpenSettings();

        Assert.Equal(["violet", "midnight", "ember", "graphite", "aurora", "light"], settings.Icons.Select(icon => icon.Id));
        Assert.All(settings.Icons, icon => Assert.False(string.IsNullOrWhiteSpace(icon.Name)));
        Assert.Equal(6, settings.Icons.Select(icon => icon.Name).Distinct().Count());
        Assert.All(settings.Icons, icon =>
        {
            Assert.NotNull(icon.Preview);
            Assert.True(icon.Preview.Width > 0);
        });
        Assert.Equal("violet", settings.SelectedIcon.Id);
        Assert.Equal(["violet"], settings.Icons.Where(icon => icon.IsSelected).Select(icon => icon.Id));
    }

    [Fact]
    public void Choosing_an_icon_applies_it_and_saves_it_at_once()
    {
        var settings = OpenSettings();

        settings.SelectedIcon = settings.Icons.Single(icon => icon.Id == "aurora");

        Assert.Equal("aurora", Fixture.Appearance.Icons[^1]);
        Assert.Equal("aurora", Vm.AppIcon);
        Assert.Equal("aurora", Saved.AppIcon);
        Assert.Equal(["aurora"], settings.Icons.Where(icon => icon.IsSelected).Select(icon => icon.Id));
    }

    [Fact]
    public void Marking_a_tile_as_selected_chooses_that_icon()
    {
        var settings = OpenSettings();

        settings.Icons.Single(icon => icon.Id == "graphite").IsSelected = true;

        Assert.Equal("graphite", settings.SelectedIcon.Id);
        Assert.Equal("graphite", Saved.AppIcon);
    }

    [Fact]
    public void Choosing_an_icon_does_not_mark_the_project_as_changed()
    {
        var settings = OpenSettings();

        settings.SelectedIcon = settings.Icons[2];
        settings.SelectedTheme = settings.Themes[2];

        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void Theme_and_icon_keep_the_other_saved_settings()
    {
        Vm.LatencyCompensationMs = 90;
        var settings = OpenSettings();

        settings.SelectedIcon = settings.Icons[1];

        Assert.Equal(90, Saved.LatencyCompensationMs);
        Assert.Equal("midnight", Saved.AppIcon);
    }

    [Fact]
    public void The_sync_values_read_and_write_through_the_main_view_model()
    {
        var settings = OpenSettings();
        var raised = new List<string?>();
        settings.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        settings.LatencyCompensationMs = 120;
        settings.PhraseEndCapMs = 2500;

        Assert.Equal(120, Vm.LatencyCompensationMs);
        Assert.Equal(2500, Vm.PhraseEndCapMs);
        Assert.Equal(120, Saved.LatencyCompensationMs);
        Assert.Contains(nameof(SettingsViewModel.LatencyCompensationMs), raised);

        Vm.LatencyCompensationMs = 40;

        Assert.Equal(40, settings.LatencyCompensationMs);
    }

    [Fact]
    public void The_suggestions_switch_is_shared_with_the_help_menu()
    {
        var settings = OpenSettings();

        settings.HintsEnabled = false;

        Assert.False(Vm.HintsEnabled);
        Assert.False(Saved.HintsEnabled);

        Vm.HintsEnabled = true;

        Assert.True(settings.HintsEnabled);
    }

    [Fact]
    public async Task Showing_the_guide_again_uses_the_help_command()
    {
        await OpenAsync();
        var settings = OpenSettings();

        Assert.Same(Vm.ShowGuideCommand, settings.ShowGuideCommand);
        settings.ShowGuideCommand.Execute(null);

        Assert.True(Vm.IsGuideVisible);
    }

    [Fact]
    public void A_null_dialog_appearance_does_nothing()
    {
        IAppearance appearance = new NullAppearance();

        appearance.ApplyTheme("dark");
        appearance.ApplyIcon("ember");
    }
}
