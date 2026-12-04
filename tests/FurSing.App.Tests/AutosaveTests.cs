using System.Text.Json;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests;

public sealed class AutosaveTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();
    private readonly BackupFolder _backups;

    public AutosaveTests()
    {
        _backups = new BackupFolder(Path.Combine(_fixture.Folder, "auto"));
        Vm.AutosaveFolder = _backups.Path;
    }

    private MainViewModel Vm => _fixture.ViewModel;

    private FakeDialogService Dialogs => _fixture.Dialogs;

    public void Dispose() => _fixture.Dispose();

    private string[] Files() => [.. _backups.ProjectFiles(), .. _backups.SidecarFiles()];

    private void MakeDirty() => Vm.Title = "Algo";

    // ---- Cuándo escribe ----

    [Fact]
    public void Nothing_is_written_without_an_autosave_folder()
    {
        Vm.AutosaveFolder = null;
        MakeDirty();

        Vm.AutosaveNow();

        Assert.False(Directory.Exists(_backups.Path));
    }

    [Fact]
    public void Nothing_is_written_when_the_document_is_not_dirty()
    {
        Vm.AutosaveNow();

        Assert.False(Directory.Exists(_backups.Path));
    }

    [Fact]
    public void Nothing_is_written_while_syncing()
    {
        MakeDirty();
        Vm.IsSyncing = true;

        Vm.AutosaveNow();

        Assert.False(Directory.Exists(_backups.Path));
    }

    [Fact]
    public void Nothing_is_written_while_exporting()
    {
        MakeDirty();
        Vm.IsExporting = true;

        Vm.AutosaveNow();

        Assert.False(Directory.Exists(_backups.Path));
    }

    [Fact]
    public void A_dirty_untitled_project_writes_both_files_with_a_null_original_path()
    {
        MakeDirty();
        var before = DateTime.UtcNow.AddSeconds(-1);

        Vm.AutosaveNow();

        var project = Assert.Single(_backups.ProjectFiles());
        var sidecar = Assert.Single(_backups.SidecarFiles());
        var id = Path.GetFileNameWithoutExtension(project)["autosave-".Length..];
        Assert.Equal(32, id.Length);
        Assert.True(Guid.TryParseExact(id, "N", out _));
        Assert.Equal(_backups.SidecarOf(id), sidecar);

        using var json = JsonDocument.Parse(File.ReadAllText(sidecar));
        Assert.Equal(Environment.ProcessId, json.RootElement.GetProperty("processId").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("originalPath").ValueKind);
        var savedAt = json.RootElement.GetProperty("savedAt").GetString()!;
        Assert.EndsWith("Z", savedAt);
        var parsed = DateTime.Parse(savedAt, null, System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.Equal(DateTimeKind.Utc, parsed.Kind);
        Assert.InRange(parsed, before, DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task A_saved_project_records_its_full_path_in_the_sidecar()
    {
        var path = _fixture.SaveProject(ViewModelFixture.CreateProject(null));
        await Vm.OpenProjectAsync(path);
        MakeDirty();

        Vm.AutosaveNow();

        using var json = JsonDocument.Parse(File.ReadAllText(Assert.Single(_backups.SidecarFiles())));
        Assert.Equal(path, json.RootElement.GetProperty("originalPath").GetString());
    }

    [Fact]
    public async Task The_backup_loads_with_the_same_content_and_absolute_paths()
    {
        var audio = _fixture.CreateFile("cancion.mp3");
        var image = _fixture.CreateFile("fondo.png");
        var source = ViewModelFixture.CreateProject(audio);
        source.Style.Background = image;
        source.Style.FontSize = 40;
        await Vm.OpenProjectAsync(_fixture.SaveProject(source));
        Vm.Title = "Otro título";

        Vm.AutosaveNow();

        var saved = ProjectFile.Load(Assert.Single(_backups.ProjectFiles()));
        var expected = Vm.Document.Project;
        Assert.Equal("Otro título", saved.Metadata.Title);
        Assert.Equal(expected.Metadata.Artist, saved.Metadata.Artist);
        Assert.Equal(expected.Metadata.Album, saved.Metadata.Album);
        Assert.Equal(expected.Lines.Count, saved.Lines.Count);
        Assert.Equal(
            expected.Lines.SelectMany(l => l.Words).Select(w => (w.Text, w.StartMs, w.EndMs)),
            saved.Lines.SelectMany(l => l.Words).Select(w => (w.Text, w.StartMs, w.EndMs)));
        Assert.Equal(expected.Style.Background, saved.Style.Background);
        Assert.Equal(image, saved.Style.Background);
        Assert.Equal(audio, saved.Audio!.Path);
        Assert.Equal(expected.Style.FontFamily, saved.Style.FontFamily);
        Assert.Equal(expected.Style.FontSize, saved.Style.FontSize);
    }

    [Fact]
    public async Task Autosaving_changes_nothing_visible()
    {
        var path = _fixture.SaveProject(ViewModelFixture.CreateProject(null));
        await Vm.OpenProjectAsync(path);
        MakeDirty();
        var version = Vm.Document.Version;
        var title = Vm.WindowTitle;
        var status = Vm.StatusText;

        Vm.AutosaveNow();

        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(path, Vm.Document.FilePath);
        Assert.Equal(version, Vm.Document.Version);
        Assert.Equal(title, Vm.WindowTitle);
        Assert.Equal(status, Vm.StatusText);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public void A_folder_that_cannot_be_created_fails_silently()
    {
        var blocker = _fixture.CreateFile("bloqueo");
        Vm.AutosaveFolder = blocker;
        MakeDirty();
        var status = Vm.StatusText;

        Vm.AutosaveNow();

        Assert.Empty(Dialogs.Errors);
        Assert.Equal(status, Vm.StatusText);
        Assert.True(File.Exists(blocker));
    }

    // ---- Cuándo borra ----

    private void WriteOwn()
    {
        MakeDirty();
        Vm.AutosaveNow();
        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public void Save_deletes_the_files()
    {
        WriteOwn();
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "a.fursing"));

        Vm.SaveCommand.Execute(null);

        Assert.Empty(Files());
    }

    [Fact]
    public async Task Save_As_deletes_the_files()
    {
        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));
        WriteOwn();
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "b.fursing"));

        Vm.SaveAsCommand.Execute(null);

        Assert.Empty(Files());
    }

    [Fact]
    public void New_deletes_the_files()
    {
        WriteOwn();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Vm.NewCommand.Execute(null);

        Assert.Empty(Files());
    }

    [Fact]
    public async Task Open_deletes_the_files()
    {
        WriteOwn();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));

        Assert.Empty(Files());
    }

    [Fact]
    public void Closing_with_save_deletes_the_files()
    {
        WriteOwn();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Save);
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "c.fursing"));

        Assert.True(Vm.ConfirmClose());

        Assert.Empty(Files());
    }

    [Fact]
    public void Closing_without_saving_deletes_the_files()
    {
        WriteOwn();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Assert.True(Vm.ConfirmClose());

        Assert.Empty(Files());
    }

    [Fact]
    public void A_cancelled_close_keeps_the_files()
    {
        WriteOwn();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        Assert.False(Vm.ConfirmClose());

        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public void Dispose_alone_keeps_the_files()
    {
        WriteOwn();

        Vm.Dispose();

        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public void Deleting_without_files_or_folder_is_harmless()
    {
        Vm.AutosaveFolder = Path.Combine(_fixture.Folder, "no-existe");
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);
        MakeDirty();

        Assert.True(Vm.ConfirmClose());
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public void The_sidecar_is_written_before_the_project()
    {
        Directory.CreateDirectory(Vm.OwnProjectPath);
        MakeDirty();

        Vm.AutosaveNow();

        Assert.True(File.Exists(Vm.OwnSidecarPath));
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public void A_failed_sidecar_write_is_swallowed_and_writes_no_project()
    {
        Directory.CreateDirectory(Vm.OwnSidecarPath);
        MakeDirty();
        var status = Vm.StatusText;

        Vm.AutosaveNow();

        Assert.False(File.Exists(Vm.OwnProjectPath));
        Assert.Empty(Dialogs.Errors);
        Assert.Equal(status, Vm.StatusText);
    }

    [Fact]
    public void Deleting_the_own_files_also_removes_the_leftovers_of_an_interrupted_write()
    {
        WriteOwn();
        File.WriteAllText(Vm.OwnSidecarPath + ".tmp", "a medias");
        File.WriteAllText(Vm.OwnProjectPath + ".tmp", "a medias");
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "d.fursing"));

        Vm.SaveCommand.Execute(null);

        Assert.Empty(Directory.GetFiles(_backups.Path));
    }

    // ---- Temporizador ----

    [Fact]
    public void The_timer_follows_the_folder_and_stops_on_dispose()
    {
        using var vm = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), _fixture.SettingsPath);
        Assert.False(vm.IsAutosaveTimerRunning);

        vm.AutosaveFolder = _backups.Path;
        Assert.True(vm.IsAutosaveTimerRunning);

        vm.AutosaveFolder = null;
        Assert.False(vm.IsAutosaveTimerRunning);

        vm.AutosaveFolder = _backups.Path;
        vm.Dispose();
        Assert.False(vm.IsAutosaveTimerRunning);
    }

    // ---- Propietario ----

    [Fact]
    public void The_default_owner_check_knows_the_current_process_and_rejects_unknown_ones()
    {
        var vm = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), _fixture.SettingsPath);
        try
        {
            Assert.True(vm.IsAutosaveOwnerRunning(Environment.ProcessId));
            Assert.False(vm.IsAutosaveOwnerRunning(int.MaxValue));
        }
        finally
        {
            vm.Dispose();
        }
    }
}
