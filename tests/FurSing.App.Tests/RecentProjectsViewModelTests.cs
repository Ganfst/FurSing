using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

public sealed class RecentProjectsViewModelTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private MainViewModel Vm => _fixture.ViewModel;

    private FakeDialogService Dialogs => _fixture.Dialogs;

    public void Dispose() => _fixture.Dispose();

    private List<string> OnDisk() => AppSettingsStore.LoadRecentProjects(_fixture.SettingsPath) ?? [];

    private string[] Shown() => Vm.RecentProjects.Select(item => item.Path).ToArray();

    private string Project(string name) => _fixture.SaveProject(ViewModelFixture.CreateProject(null), name);

    // ---- Elemento y construcción ----

    [Fact]
    public void FromPath_splits_name_and_folder()
    {
        var item = RecentProjectItem.FromPath(Path.Combine("C:\\", "Musica", "Rock", "tema.fursing"));

        Assert.Equal("tema", item.Name);
        Assert.Equal(Path.Combine("C:\\", "Musica", "Rock"), item.Folder);
        Assert.Equal("", RecentProjectItem.FromPath("tema.fursing").Folder);
    }

    [Fact]
    public void A_new_view_model_starts_empty_and_calls_the_shell_once()
    {
        Assert.Empty(Vm.RecentProjects);
        Assert.False(Vm.HasRecentProjects);
        Assert.Single(_fixture.Shell.Calls);
        Assert.Empty(_fixture.Shell.Calls[0]);
    }

    [Fact]
    public void A_settings_file_with_recents_shows_them_in_order_without_checking_the_files()
    {
        var settings = Path.Combine(_fixture.Folder, "otros.json");
        string[] paths =
        [
            Path.Combine(_fixture.Folder, "a.fursing"),
            Path.Combine(_fixture.Folder, "b.fursing"),
            Path.Combine(_fixture.Folder, "c.fursing"),
        ];
        AppSettingsStore.Save(new AppSettings { RecentProjects = [.. paths] }, settings);
        var shell = new FakeShellIntegration();

        using var vm = new MainViewModel(Dialogs, new FakeAudioPlayer(), settings, shellIntegration: shell);

        Assert.Equal(paths, vm.RecentProjects.Select(item => item.Path));
        Assert.True(vm.HasRecentProjects);
        Assert.Equal([paths], shell.Calls);
    }

    // ---- Qué añade a la lista ----

    [Fact]
    public async Task Opening_from_the_dialog_adds_the_project()
    {
        var path = Project("uno.fursing");
        Dialogs.ProjectOpenPicks.Enqueue(path);

        await Vm.OpenCommand.ExecuteAsync(null);

        Assert.Equal([path], Shown());
        Assert.Equal([path], OnDisk());
        Assert.Equal("uno", Vm.RecentProjects[0].Name);
    }

    [Fact]
    public async Task OpenFilesAsync_with_a_project_adds_it()
    {
        var path = Project("uno.fursing");

        await Vm.OpenFilesAsync([path]);

        Assert.Equal([path], Shown());
    }

    [Fact]
    public void Save_and_Save_As_add_the_path_just_written()
    {
        var first = Path.Combine(_fixture.Folder, "s1.fursing");
        var second = Path.Combine(_fixture.Folder, "s2.fursing");
        Dialogs.ProjectSavePicks.Enqueue(first);
        Vm.SaveCommand.Execute(null);
        Assert.Equal([first], Shown());

        Dialogs.ProjectSavePicks.Enqueue(second);
        Vm.SaveAsCommand.Execute(null);

        Assert.Equal([second, first], Shown());
        Assert.Equal([second, first], OnDisk());
    }

    [Fact]
    public async Task A_second_project_goes_first_and_the_same_one_twice_is_not_duplicated()
    {
        var one = Project("uno.fursing");
        var two = Project("dos.fursing");

        await Vm.OpenProjectAsync(one);
        await Vm.OpenProjectAsync(two);
        Assert.Equal([two, one], Shown());

        await Vm.OpenProjectAsync(one);
        Assert.Equal([one, two], Shown());
        Assert.Equal([one, two], OnDisk());
    }

    [Fact]
    public async Task The_list_keeps_at_most_ten()
    {
        var paths = Enumerable.Range(0, 12).Select(i => Project($"p{i}.fursing")).ToList();

        foreach (var path in paths)
            await Vm.OpenProjectAsync(path);

        Assert.Equal(10, Vm.RecentProjects.Count);
        Assert.Equal(paths[11], Vm.RecentProjects[0].Path);
        Assert.Equal(paths[2], Vm.RecentProjects[9].Path);
        Assert.Equal(10, OnDisk().Count);
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_adds_nothing()
    {
        var path = _fixture.CreateFile("roto.fursing", "no es json");

        await Vm.OpenProjectAsync(path);

        Assert.Empty(Vm.RecentProjects);
        Assert.Single(_fixture.Shell.Calls);
        Assert.Single(Dialogs.Errors);
    }

    [Fact]
    public async Task An_open_cancelled_at_the_save_question_adds_nothing()
    {
        Vm.Document.MarkDirty();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        await Vm.OpenProjectAsync(Project("uno.fursing"));

        Assert.Empty(Vm.RecentProjects);
        Assert.Single(_fixture.Shell.Calls);
    }

    // ---- OpenRecentCommand ----

    [Fact]
    public async Task OpenRecent_with_null_or_empty_does_nothing()
    {
        await Vm.OpenRecentCommand.ExecuteAsync(null);
        await Vm.OpenRecentCommand.ExecuteAsync("");

        Assert.Empty(Dialogs.Errors);
        Assert.Empty(Vm.RecentProjects);
        Assert.Null(Vm.Document.FilePath);
    }

    [Fact]
    public async Task OpenRecent_opens_the_file_like_the_dialog_does()
    {
        var path = Project("uno.fursing");

        await Vm.OpenRecentCommand.ExecuteAsync(path);

        Assert.Equal(path, Vm.Document.FilePath);
        Assert.Equal([path], Shown());
    }

    [Fact]
    public async Task OpenRecent_asks_to_save_changes_and_honours_cancel()
    {
        var path = Project("uno.fursing");
        Vm.Document.MarkDirty();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        await Vm.OpenRecentCommand.ExecuteAsync(path);

        Assert.Single(Dialogs.SaveChangesAsked);
        Assert.Null(Vm.Document.FilePath);
        Assert.Empty(Vm.RecentProjects);
    }

    [Fact]
    public async Task OpenRecent_with_a_missing_file_removes_the_entry_and_changes_nothing_else()
    {
        var keep = Project("uno.fursing");
        var gone = Project("dos.fursing");
        await Vm.OpenProjectAsync(gone);
        await Vm.OpenProjectAsync(keep);
        Vm.Document.MarkDirty();
        File.Delete(gone);

        await Vm.OpenRecentCommand.ExecuteAsync(gone);

        Assert.Equal([string.Format(Strings.RecentMissing, gone)], Dialogs.Errors);
        Assert.Equal([keep], Shown());
        Assert.Equal([keep], OnDisk());
        Assert.Equal(keep, Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.SaveChangesAsked);
    }

    [Fact]
    public void OpenRecent_is_disabled_while_syncing()
    {
        Vm.IsSyncing = true;
        Assert.False(Vm.OpenRecentCommand.CanExecute("x"));

        Vm.IsSyncing = false;
        Assert.True(Vm.OpenRecentCommand.CanExecute("x"));
    }

    // ---- Persistencia ----

    [Fact]
    public void Entries_written_by_another_window_are_kept()
    {
        var other = Path.Combine(_fixture.Folder, "otra.fursing");
        AppSettingsStore.Save(new AppSettings { RecentProjects = [other] }, _fixture.SettingsPath);
        var saved = Path.Combine(_fixture.Folder, "mia.fursing");
        Dialogs.ProjectSavePicks.Enqueue(saved);

        Vm.SaveCommand.Execute(null);

        Assert.Equal([saved, other], OnDisk());
        Assert.Equal([saved, other], Shown());
    }

    [Fact]
    public void Changing_the_latency_does_not_lose_entries_written_by_another_window()
    {
        var other = Path.Combine(_fixture.Folder, "otra.fursing");
        AppSettingsStore.Save(new AppSettings { RecentProjects = [other] }, _fixture.SettingsPath);

        Vm.LatencyCompensationMs = 120;

        var loaded = AppSettingsStore.Load(_fixture.SettingsPath);
        Assert.Equal(120, loaded.LatencyCompensationMs);
        Assert.Equal([other], loaded.RecentProjects);
        Assert.Equal([other], Shown());
        Assert.Equal(2, _fixture.Shell.Calls.Count);
    }

    [Fact]
    public void The_phrase_cap_goes_through_the_same_path()
    {
        var other = Path.Combine(_fixture.Folder, "otra.fursing");
        AppSettingsStore.Save(new AppSettings { RecentProjects = [other] }, _fixture.SettingsPath);

        Vm.PhraseEndCapMs = 900;

        var loaded = AppSettingsStore.Load(_fixture.SettingsPath);
        Assert.Equal(900, loaded.PhraseEndCapMs);
        Assert.Equal([other], loaded.RecentProjects);
    }

    [Fact]
    public async Task A_settings_file_that_cannot_be_written_does_not_throw_or_show_a_dialog()
    {
        Directory.CreateDirectory(_fixture.SettingsPath);
        var path = Project("uno.fursing");

        await Vm.OpenProjectAsync(path);

        Assert.Equal([path], Shown());
        Assert.Empty(Dialogs.Errors);
        Vm.LatencyCompensationMs = 120;
        Assert.Equal(Strings.StatusSettingsSaveFailed, Vm.StatusText);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task A_recent_only_update_that_leaves_the_list_unchanged_does_not_rewrite_the_file()
    {
        await Vm.OpenProjectAsync(Project("uno.fursing"));
        var old = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_fixture.SettingsPath, old);

        Vm.SaveCommand.Execute(null);

        Assert.Equal(old, File.GetLastWriteTimeUtc(_fixture.SettingsPath));
    }

    [Fact]
    public async Task After_a_failed_write_the_in_memory_list_is_the_authority_until_a_write_succeeds()
    {
        var one = Project("uno.fursing");
        var two = Project("dos.fursing");
        await Vm.OpenProjectAsync(one);
        File.SetAttributes(_fixture.SettingsPath, FileAttributes.ReadOnly);
        try
        {
            await Vm.OpenProjectAsync(two);
            Assert.Equal([two, one], Shown());
        }
        finally
        {
            File.SetAttributes(_fixture.SettingsPath, FileAttributes.Normal);
        }

        Vm.LatencyCompensationMs = 120;

        Assert.Equal([two, one], OnDisk());
        Assert.Equal([two, one], Shown());
    }

    [Fact]
    public void A_path_the_settings_writer_rejects_does_not_escape_the_save()
    {
        // Un nombre con un sustituto UTF-16 suelto es válido en NTFS pero el escritor de JSON lo rechaza.
        var path = Path.Combine(_fixture.Folder, "roto\uD800.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);

        Vm.SaveCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.Errors);
        Assert.Equal([path], Shown());
    }

    // ---- Integración con Windows ----

    [Fact]
    public async Task The_shell_gets_one_snapshot_per_change_and_none_without_change()
    {
        var one = Project("uno.fursing");
        var two = Project("dos.fursing");

        await Vm.OpenProjectAsync(one);
        Vm.SaveCommand.Execute(null);
        Vm.SaveCommand.Execute(null);
        Assert.Equal(2, _fixture.Shell.Calls.Count);

        await Vm.OpenProjectAsync(two);

        Assert.Equal(3, _fixture.Shell.Calls.Count);
        Assert.Empty(_fixture.Shell.Calls[0]);
        Assert.Equal([one], _fixture.Shell.Calls[1]);
        Assert.Equal([two, one], _fixture.Shell.Calls[2]);
    }

    [Fact]
    public async Task The_shell_receives_a_snapshot_that_later_changes_do_not_alter()
    {
        var one = Project("uno.fursing");
        var two = Project("dos.fursing");
        await Vm.OpenProjectAsync(one);
        var received = _fixture.Shell.Calls[^1];

        await Vm.OpenProjectAsync(two);

        Assert.Equal([one], received);
        Assert.NotSame(received, _fixture.Shell.Calls[^1]);
    }

    [Fact]
    public void HasRecentProjects_raises_PropertyChanged_when_it_changes()
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "a.fursing"));
        Vm.SaveCommand.Execute(null);

        Assert.Contains(nameof(MainViewModel.HasRecentProjects), raised);
        Assert.True(Vm.HasRecentProjects);
    }
}
