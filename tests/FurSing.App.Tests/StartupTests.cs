using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class StartupTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();
    private readonly BackupFolder _backups;

    public StartupTests()
    {
        _backups = new BackupFolder(Path.Combine(_fixture.Folder, "auto"));
        Vm.AutosaveFolder = _backups.Path;
        Vm.IsAutosaveOwnerRunning = _ => false;
    }

    private MainViewModel Vm => _fixture.ViewModel;

    private FakeDialogService Dialogs => _fixture.Dialogs;

    public void Dispose() => _fixture.Dispose();

    private void AddBackup(string? originalPath = null) => _backups.WriteBackup(
        "a", ViewModelFixture.CreateProject(null), originalPath, 1111, new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task A_recovered_backup_wins_over_the_startup_files()
    {
        var project = _fixture.SaveProject(ViewModelFixture.CreateProject(null));
        AddBackup(project);
        Dialogs.Confirmations.Enqueue(true);

        await Vm.StartAsync([project]);

        Assert.Equal(Strings.StatusRecovered, Vm.StatusText);
        Assert.Equal(project, Vm.Document.FilePath);
        Assert.Empty(Vm.RecentProjects);
    }

    [Fact]
    public async Task Without_backups_the_startup_files_are_opened()
    {
        var project = _fixture.SaveProject(ViewModelFixture.CreateProject(null));

        await Vm.StartAsync([project]);

        Assert.Equal(project, Vm.Document.FilePath);
        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task A_declined_backup_lets_the_startup_files_open()
    {
        var project = _fixture.SaveProject(ViewModelFixture.CreateProject(null));
        AddBackup(project);
        Dialogs.Confirmations.Enqueue(false);

        await Vm.StartAsync([project]);

        Assert.Equal(project, Vm.Document.FilePath);
    }

    [Fact]
    public async Task Only_the_backups_of_the_project_being_opened_are_offered()
    {
        AddBackup();
        var project = _fixture.SaveProject(ViewModelFixture.CreateProject(null));

        await Vm.StartAsync([project]);

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.True(File.Exists(_backups.ProjectOf("a")));
    }

    [Fact]
    public async Task Without_files_and_without_backups_nothing_happens()
    {
        await Vm.StartAsync([]);

        Assert.Equal(Strings.StatusReady, Vm.StatusText);
        Assert.True(Vm.IsWelcomeVisible);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Without_files_a_backup_is_still_offered()
    {
        AddBackup();
        Dialogs.Confirmations.Enqueue(true);

        await Vm.StartAsync([]);

        Assert.Equal(Strings.StatusRecovered, Vm.StatusText);
    }
}
