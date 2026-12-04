using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

/// <summary>El carril de módulos y la guía tal como se presenta en él.</summary>
public sealed class NavigationTests : ViewModelTestBase
{
    private ModuleNavItem Item(AppModule module) => Vm.Modules.Single(item => item.Module == module);

    [Theory]
    [InlineData(GuideStep.Audio, AppModule.Song)]
    [InlineData(GuideStep.Lyrics, AppModule.Lyrics)]
    [InlineData(GuideStep.Sync, AppModule.Sync)]
    [InlineData(GuideStep.Adjust, AppModule.Sync)]
    [InlineData(GuideStep.Export, AppModule.Export)]
    public void ModuleOf_maps_every_guide_step(GuideStep step, AppModule expected) =>
        Assert.Equal(expected, MainViewModel.ModuleOf(step));

    [Fact]
    public void A_new_view_model_has_six_stable_modules_and_opens_on_the_song()
    {
        Assert.Equal(
            [AppModule.Song, AppModule.Lyrics, AppModule.Sync, AppModule.Style, AppModule.Scene, AppModule.Export],
            Vm.Modules.Select(item => item.Module));
        Assert.Equal(
            [Strings.NavSong, Strings.NavLyrics, Strings.NavSync, Strings.NavStyle, Strings.NavScene, Strings.NavExport],
            Vm.Modules.Select(item => item.Title));
        Assert.All(Vm.Modules, item => Assert.False(string.IsNullOrEmpty(item.Glyph)));
        Assert.Same(Vm.Modules, Vm.Modules);

        Assert.Equal(AppModule.Song, Vm.SelectedModule);
        Assert.Equal(StylePage.Text, Vm.SelectedStylePage);
        Assert.Equal(ScenePage.Cover, Vm.SelectedScenePage);
        Assert.True(Item(AppModule.Song).IsSelected);
        Assert.True(Item(AppModule.Song).IsCurrent);
        Assert.All(Vm.Modules, item => Assert.False(item.IsDone));
    }

    [Fact]
    public void The_panel_title_follows_the_selected_module()
    {
        var changes = new List<string?>();
        Vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Vm.SelectModuleCommand.Execute(AppModule.Scene);

        Assert.Equal(Strings.NavScene, Vm.SelectedModuleTitle);
        Assert.Contains(nameof(MainViewModel.SelectedModuleTitle), changes);
    }

    [Fact]
    public void Selecting_a_module_updates_the_selected_flags()
    {
        Vm.SelectModuleCommand.Execute(AppModule.Style);

        Assert.Equal(AppModule.Style, Vm.SelectedModule);
        Assert.Equal([AppModule.Style], Vm.Modules.Where(item => item.IsSelected).Select(item => item.Module));
    }

    [Fact]
    public void Setting_the_property_selects_the_module_and_raises_the_change()
    {
        Vm.DismissWelcomeCommand.Execute(null);
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.SelectedModule = AppModule.Scene;

        Assert.Equal(AppModule.Scene, Vm.SelectedModule);
        Assert.Contains(nameof(MainViewModel.SelectedModule), raised);
    }

    [Fact]
    public async Task A_module_cannot_be_changed_while_syncing()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);

        Assert.False(Vm.SelectModuleCommand.CanExecute(AppModule.Style));
        Vm.SelectedModule = AppModule.Style;

        Assert.Equal(AppModule.Sync, Vm.SelectedModule);
        Assert.True(Item(AppModule.Sync).IsSelected);
        Assert.False(Item(AppModule.Style).IsSelected);
    }

    [Fact]
    public async Task Starting_a_pass_selects_Sync()
    {
        await OpenAsync();
        Vm.SelectedModule = AppModule.Lyrics;

        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(AppModule.Sync, Vm.SelectedModule);
    }

    [Fact]
    public async Task Opening_a_project_selects_the_module_of_the_current_step()
    {
        Vm.SelectedModule = AppModule.Export;
        Vm.SelectedStylePage = StylePage.Position;
        Vm.SelectedScenePage = ScenePage.Background;

        await OpenAsync(project => project.Lines.Clear());

        Assert.Equal(GuideStep.Lyrics, Vm.GuideStep);
        Assert.Equal(AppModule.Lyrics, Vm.SelectedModule);
        Assert.Equal(StylePage.Text, Vm.SelectedStylePage);
        Assert.Equal(ScenePage.Cover, Vm.SelectedScenePage);
    }

    [Fact]
    public async Task Opening_a_project_that_is_ready_to_sync_selects_Sync_and_a_reviewed_one_also_Sync()
    {
        await OpenAsync();
        Assert.Equal(AppModule.Sync, Vm.SelectedModule);

        Vm.SelectedModule = AppModule.Song;
        await OpenAsync(synced: true);

        Assert.Equal(GuideStep.Adjust, Vm.GuideStep);
        Assert.Equal(AppModule.Sync, Vm.SelectedModule);
    }

    [Fact]
    public async Task Creating_a_project_selects_the_module_of_its_step()
    {
        await OpenAsync();
        Vm.SelectedModule = AppModule.Export;

        Vm.NewProject();

        Assert.Equal(AppModule.Song, Vm.SelectedModule);
    }

    [Fact]
    public async Task Done_and_current_follow_the_guide_steps()
    {
        await OpenAsync();

        Assert.True(Item(AppModule.Song).IsDone);
        Assert.True(Item(AppModule.Lyrics).IsDone);
        Assert.False(Item(AppModule.Sync).IsDone);
        Assert.True(Item(AppModule.Sync).IsCurrent);
        Assert.False(Item(AppModule.Song).IsCurrent);
        Assert.False(Item(AppModule.Export).IsDone);
    }

    [Fact]
    public async Task Sync_is_done_only_when_both_its_steps_are()
    {
        await OpenAsync(synced: true);

        // Revisa es el paso actual: Sincronía aún no está hecha.
        Assert.False(Item(AppModule.Sync).IsDone);
        Assert.True(Item(AppModule.Sync).IsCurrent);

        Vm.HasExported = true;

        Assert.True(Item(AppModule.Sync).IsDone);
        Assert.True(Item(AppModule.Export).IsDone);
    }

    [Fact]
    public async Task Style_and_Scene_are_never_done_nor_current()
    {
        await OpenAsync(synced: true);
        Vm.HasExported = true;

        foreach (var module in new[] { AppModule.Style, AppModule.Scene })
        {
            Assert.False(Item(module).IsDone);
            Assert.False(Item(module).IsCurrent);
        }
    }

    [Fact]
    public async Task Progress_counts_done_steps_over_five()
    {
        Assert.Equal(0, Vm.GuideProgress);

        await OpenAsync();
        Assert.Equal(2 / 5.0, Vm.GuideProgress);

        await OpenAsync(synced: true);
        Assert.Equal(3 / 5.0, Vm.GuideProgress);

        Vm.HasExported = true;
        Assert.Equal(1.0, Vm.GuideProgress);
    }

    [Fact]
    public async Task The_caption_names_the_current_step_and_says_ready_after_exporting()
    {
        Assert.Equal("PASO 1 DE 5", Vm.GuideCaption);

        await OpenAsync();
        Assert.Equal("PASO 3 DE 5", Vm.GuideCaption);

        await OpenAsync(synced: true);
        Assert.Equal("PASO 4 DE 5", Vm.GuideCaption);

        Vm.HasExported = true;
        Assert.Equal(Strings.GuideCaptionDone, Vm.GuideCaption);
    }

    [Fact]
    public async Task The_primary_label_follows_the_primary_action()
    {
        Assert.True(Vm.HasGuidePrimary);
        Assert.Equal(Vm.ChooseAudioLabel, Vm.GuidePrimaryLabel);

        await OpenAsync();
        Assert.Equal(Vm.StartSyncLabel, Vm.GuidePrimaryLabel);

        Vm.StartSyncCommand.Execute(null);
        Assert.Equal(Strings.StopSync, Vm.GuidePrimaryLabel);

        Vm.StopSync(SyncStopReason.UserStopped);
        await OpenAsync(synced: true);
        Assert.Equal(Strings.ExportVideoButton, Vm.GuidePrimaryLabel);

        Vm.HasExported = true;
        Assert.False(Vm.HasGuidePrimary);
        Assert.Equal("", Vm.GuidePrimaryLabel);
        Assert.False(Vm.GuidePrimaryCommand.CanExecute(null));
    }

    [Fact]
    public void Executing_the_primary_action_first_selects_its_module()
    {
        Vm.SelectedModule = AppModule.Export;
        Dialogs.AudioPicks.Enqueue(null);

        Vm.GuidePrimaryCommand.Execute(null);

        Assert.Equal(AppModule.Song, Vm.SelectedModule);
        Assert.Single(Dialogs.AudioPickCalls);
    }

    [Fact]
    public async Task The_primary_action_can_edit_the_lyrics()
    {
        await OpenAsync(project => project.Lines.Clear());
        Vm.SelectedModule = AppModule.Style;
        Dialogs.LyricsResults.Enqueue(null);

        Assert.Equal(PrimaryAction.EditLyrics, Vm.PrimaryAction);
        Vm.GuidePrimaryCommand.Execute(null);

        Assert.Equal(AppModule.Lyrics, Vm.SelectedModule);
        Assert.Equal(1, Dialogs.EditLyricsCalls);
    }

    [Fact]
    public async Task The_primary_action_starts_and_stops_the_pass()
    {
        await OpenAsync();
        Vm.SelectedModule = AppModule.Style;

        Vm.GuidePrimaryCommand.Execute(null);

        Assert.True(Vm.IsSyncing);
        Assert.Equal(AppModule.Sync, Vm.SelectedModule);
        Assert.Equal(PrimaryAction.StopSync, Vm.PrimaryAction);

        Vm.GuidePrimaryCommand.Execute(null);

        Assert.False(Vm.IsSyncing);
    }

    [Fact]
    public async Task The_primary_command_raises_CanExecuteChanged_when_the_action_changes()
    {
        var raised = 0;
        Vm.GuidePrimaryCommand.CanExecuteChanged += (_, _) => raised++;

        await OpenAsync();

        Assert.True(raised > 0);
        Assert.True(Vm.GuidePrimaryCommand.CanExecute(null));
    }
}
