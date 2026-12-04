using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

/// <summary>«Guía vista» y «sugerencias»: cuándo cambian y cuándo se escriben los ajustes.</summary>
public sealed class GuideSettingsViewModelTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private MainViewModel Vm => _fixture.ViewModel;

    public void Dispose() => _fixture.Dispose();

    private bool SettingsFileExists => File.Exists(_fixture.SettingsPath);

    private AppSettings OnDisk() => AppSettingsStore.Load(_fixture.SettingsPath);

    private MainViewModel Reopen() =>
        new(new FakeDialogService(), new FakeAudioPlayer(), _fixture.SettingsPath, shellIntegration: new FakeShellIntegration());

    // ---- Guía vista ----

    [Fact]
    public void It_starts_as_the_settings_say()
    {
        Assert.False(Vm.GuideSeen);

        File.WriteAllText(_fixture.SettingsPath, "{ \"guideSeen\": true }");
        using var other = Reopen();

        Assert.True(other.GuideSeen);
        Assert.True(other.IsWelcomeVisible);
    }

    [Fact]
    public void SkipWelcome_hides_the_welcome_without_marking_the_guide_and_writes_nothing()
    {
        Vm.SkipWelcome();

        Assert.False(Vm.IsWelcomeVisible);
        Assert.False(Vm.GuideSeen);
        Assert.False(SettingsFileExists);

        // Ya oculta: ni Nuevo ni una modificación vuelven a tocarla.
        Vm.NewCommand.Execute(null);
        Vm.Document.MarkDirty();
        Assert.False(Vm.GuideSeen);
    }

    [Fact]
    public void DismissWelcome_marks_it_and_writes_at_once()
    {
        Vm.DismissWelcomeCommand.Execute(null);

        Assert.True(Vm.GuideSeen);
        Assert.True(OnDisk().GuideSeen);
        using var other = Reopen();
        Assert.True(other.GuideSeen);
    }

    [Fact]
    public void A_plain_document_change_marks_it_in_memory_without_writing()
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.Document.MarkDirty();

        Assert.True(Vm.GuideSeen);
        Assert.Contains(nameof(MainViewModel.GuideSeen), raised);
        Assert.False(SettingsFileExists);
    }

    [Fact]
    public void The_next_recent_list_write_carries_it()
    {
        Vm.Document.MarkDirty();
        Assert.False(SettingsFileExists);
        _fixture.Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "a.fursing"));

        Vm.SaveCommand.Execute(null);

        Assert.True(OnDisk().GuideSeen);
        Assert.Single(OnDisk().RecentProjects);
        using var other = Reopen();
        Assert.True(other.GuideSeen);
    }

    [Fact]
    public async Task Opening_a_project_hides_the_welcome_and_the_recent_write_carries_it()
    {
        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));

        Assert.True(Vm.GuideSeen);
        Assert.True(OnDisk().GuideSeen);
    }

    [Fact]
    public async Task Dropping_files_marks_it_in_memory_only()
    {
        await Vm.OpenFilesAsync([_fixture.CreateFile("a.mp3")]);

        Assert.True(Vm.GuideSeen);
        Assert.False(SettingsFileExists);
    }

    [Fact]
    public async Task WelcomeStart_with_a_chosen_file_loads_the_audio_marks_it_and_writes_at_once()
    {
        var audio = _fixture.CreateFile("a.mp3");
        _fixture.Dialogs.AudioPicks.Enqueue(audio);

        await Vm.WelcomeStartCommand.ExecuteAsync(null);

        Assert.True(Vm.HasAudio);
        Assert.Single(_fixture.Dialogs.AudioPickCalls);
        Assert.False(Vm.IsWelcomeVisible);
        Assert.True(Vm.GuideSeen);
        Assert.True(OnDisk().GuideSeen);
    }

    [Fact]
    public async Task WelcomeStart_with_a_cancelled_picker_leaves_the_welcome_and_writes_nothing()
    {
        _fixture.Dialogs.AudioPicks.Enqueue(null);

        await Vm.WelcomeStartCommand.ExecuteAsync(null);

        Assert.Single(_fixture.Dialogs.AudioPickCalls);
        Assert.True(Vm.IsWelcomeVisible);
        Assert.False(Vm.HasAudio);
        Assert.False(Vm.GuideSeen);
        Assert.False(SettingsFileExists);
    }

    [Fact]
    public void WelcomeStart_cannot_execute_while_syncing_like_ChooseAudio()
    {
        Vm.IsSyncing = true;

        Assert.False(Vm.WelcomeStartCommand.CanExecute(null));
        Assert.Equal(Vm.ChooseAudioCommand.CanExecute(null), Vm.WelcomeStartCommand.CanExecute(null));
    }

    [Fact]
    public void CloseGuide_marks_it_and_writes_at_once_even_after_SkipWelcome()
    {
        Vm.SkipWelcome();
        Vm.ShowGuideCommand.Execute(null);

        Vm.CloseGuideCommand.Execute(null);

        Assert.False(Vm.IsGuideVisible);
        Assert.True(Vm.GuideSeen);
        Assert.True(OnDisk().GuideSeen);
    }

    [Fact]
    public void It_never_goes_back_to_false()
    {
        Vm.DismissWelcomeCommand.Execute(null);

        Vm.NewCommand.Execute(null);
        Vm.ShowGuideCommand.Execute(null);

        Assert.True(Vm.GuideSeen);
    }

    // ---- Sugerencias ----

    [Fact]
    public void Hints_are_on_by_default_and_the_two_visibilities_are_opposite()
    {
        Assert.True(Vm.HintsEnabled);
        Assert.True(Vm.IsGuideBarVisible);
        Assert.False(Vm.IsSyncHintVisible);
    }

    [Fact]
    public void Switching_them_off_writes_once_and_updates_the_visibilities()
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.HintsEnabled = false;

        Assert.False(OnDisk().HintsEnabled);
        Assert.False(Vm.IsGuideBarVisible);
        Assert.True(Vm.IsSyncHintVisible);
        Assert.Contains(nameof(MainViewModel.IsGuideBarVisible), raised);
        Assert.Contains(nameof(MainViewModel.IsSyncHintVisible), raised);
    }

    [Fact]
    public void Setting_the_same_value_writes_nothing()
    {
        Vm.HintsEnabled = true;
        Assert.False(SettingsFileExists);

        Vm.HintsEnabled = false;
        File.Delete(_fixture.SettingsPath);
        Vm.HintsEnabled = false;

        Assert.False(SettingsFileExists);
    }

    [Fact]
    public void The_choice_is_kept_across_view_models()
    {
        Vm.HintsEnabled = false;

        using var other = Reopen();
        Assert.False(other.HintsEnabled);
        Assert.False(other.IsGuideBarVisible);

        other.HintsEnabled = true;
        using var third = Reopen();
        Assert.True(third.HintsEnabled);
    }

    [Fact]
    public async Task Changing_them_does_not_lose_the_recent_projects_or_the_other_settings()
    {
        Vm.LatencyCompensationMs = 120;
        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));
        var recent = OnDisk().RecentProjects;
        Assert.Single(recent);

        Vm.HintsEnabled = false;

        var saved = OnDisk();
        Assert.Equal(recent, saved.RecentProjects);
        Assert.Equal(120, saved.LatencyCompensationMs);
        Assert.True(saved.GuideSeen);
        Assert.False(saved.HintsEnabled);
    }

    [Fact]
    public async Task A_recent_list_write_keeps_the_hints_choice()
    {
        Vm.HintsEnabled = false;

        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));

        Assert.False(OnDisk().HintsEnabled);
        Assert.Single(OnDisk().RecentProjects);
    }

    [Fact]
    public void The_guide_sentence_is_computed_even_with_the_hints_off()
    {
        Vm.HintsEnabled = false;

        Assert.False(string.IsNullOrEmpty(Vm.GuideHint));
        Assert.Equal(FurSing.App.Resources.Strings.GuideHintNeedAudio, Vm.GuideHint);
    }

    // ---- Dos ventanas sobre el mismo archivo ----

    [Fact]
    public void A_write_from_a_window_that_started_earlier_keeps_the_guide_seen_by_another_window()
    {
        using var other = Reopen();
        other.CloseGuideCommand.Execute(null);
        Assert.True(OnDisk().GuideSeen);

        Vm.LatencyCompensationMs = 120;

        Assert.True(OnDisk().GuideSeen);
        Assert.True(Vm.GuideSeen);
        Assert.Equal(120, OnDisk().LatencyCompensationMs);
    }

    [Fact]
    public void A_write_from_a_window_that_did_not_touch_the_hints_keeps_the_choice_of_another_window()
    {
        using var other = Reopen();
        other.HintsEnabled = false;

        Vm.LatencyCompensationMs = 120;

        Assert.False(OnDisk().HintsEnabled);
        Assert.False(Vm.HintsEnabled);
        Assert.True(Vm.IsSyncHintVisible);
    }

    [Fact]
    public void A_window_that_changed_the_hints_after_its_last_write_wins_over_the_disk()
    {
        using var other = Reopen();
        other.HintsEnabled = false;

        Vm.HintsEnabled = false;
        Vm.HintsEnabled = true;

        Assert.True(OnDisk().HintsEnabled);
        Assert.True(Vm.HintsEnabled);
    }

    [Fact]
    public void After_a_write_the_disk_is_the_authority_for_the_hints_again()
    {
        Vm.HintsEnabled = false;
        using var other = Reopen();
        other.HintsEnabled = true;

        Vm.LatencyCompensationMs = 120;

        Assert.True(OnDisk().HintsEnabled);
        Assert.True(Vm.HintsEnabled);
    }

    [Fact]
    public void An_unreadable_settings_file_does_not_make_the_in_memory_guide_and_hints_go_back_to_defaults()
    {
        Vm.HintsEnabled = false;
        Vm.CloseGuideCommand.Execute(null);
        File.WriteAllText(_fixture.SettingsPath, "no es json");

        Vm.LatencyCompensationMs = 120;

        Assert.False(Vm.HintsEnabled);
        Assert.True(Vm.GuideSeen);
        Assert.False(OnDisk().HintsEnabled);
        Assert.True(OnDisk().GuideSeen);
    }

    [Fact]
    public void After_a_failed_write_the_in_memory_hints_are_the_authority_until_a_write_succeeds()
    {
        Vm.LatencyCompensationMs = 50;
        using var other = Reopen();
        File.SetAttributes(_fixture.SettingsPath, FileAttributes.ReadOnly);
        try
        {
            Vm.HintsEnabled = false;
        }
        finally
        {
            File.SetAttributes(_fixture.SettingsPath, FileAttributes.Normal);
        }
        other.HintsEnabled = true;

        Vm.LatencyCompensationMs = 120;

        Assert.False(OnDisk().HintsEnabled);
        Assert.False(Vm.HintsEnabled);
    }
}
