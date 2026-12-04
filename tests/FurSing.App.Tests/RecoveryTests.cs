using System.Globalization;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Model;

namespace FurSing.App.Tests;

public sealed class RecoveryTests : IDisposable
{
    private const int DeadProcess = 1111;
    private const int RunningProcess = 2222;

    private static readonly DateTime Noon = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly ViewModelFixture _fixture = new();
    private readonly BackupFolder _backups;

    public RecoveryTests()
    {
        _backups = new BackupFolder(Path.Combine(_fixture.Folder, "auto"));
        Vm.AutosaveFolder = _backups.Path;
        Vm.IsAutosaveOwnerRunning = pid => pid == RunningProcess;
    }

    private MainViewModel Vm => _fixture.ViewModel;

    private FakeDialogService Dialogs => _fixture.Dialogs;

    public void Dispose() => _fixture.Dispose();

    private void AddBackup(string id, string? originalPath = null, int pid = DeadProcess, DateTime? savedAt = null,
        string? audio = null) =>
        _backups.WriteBackup(id, ViewModelFixture.CreateProject(audio), originalPath, pid, savedAt ?? Noon);

    private static string Expected(string name, DateTime savedAtUtc) =>
        string.Format(Strings.RecoverPrompt, name, savedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));

    // ---- Salidas anticipadas ----

    [Fact]
    public async Task Without_an_autosave_folder_nothing_is_offered_or_touched()
    {
        AddBackup("a");
        Vm.AutosaveFolder = null;

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Single(_backups.ProjectFiles());
    }

    [Fact]
    public async Task A_missing_folder_returns_false()
    {
        Vm.AutosaveFolder = Path.Combine(_fixture.Folder, "no-existe");

        Assert.False(await Vm.OfferRecoveryAsync());
        Assert.False(Directory.Exists(Vm.AutosaveFolder));
    }

    [Fact]
    public async Task A_dirty_document_returns_false_and_keeps_the_backups()
    {
        AddBackup("a");
        Vm.Title = "Algo";

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Single(_backups.ProjectFiles());
    }

    [Fact]
    public async Task A_document_with_a_file_returns_false()
    {
        AddBackup("a");
        Vm.Document.MarkSaved(Path.Combine(_fixture.Folder, "x.fursing"));

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task While_syncing_returns_false()
    {
        AddBackup("a");
        Vm.IsSyncing = true;

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task An_empty_folder_returns_false()
    {
        Directory.CreateDirectory(_backups.Path);

        Assert.False(await Vm.OfferRecoveryAsync());
    }

    // ---- Ofrecer ----

    [Fact]
    public async Task A_dead_owners_backup_is_offered_with_the_original_name_and_time()
    {
        AddBackup("a", Path.Combine(_fixture.Folder, "Mi canción.fursing"));
        Dialogs.Confirmations.Enqueue(false);

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Equal([Expected("Mi canción", Noon)], Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task An_untitled_backup_is_offered_as_untitled()
    {
        AddBackup("a");
        Dialogs.Confirmations.Enqueue(false);

        await Vm.OfferRecoveryAsync();

        Assert.Equal([Expected(Strings.UntitledProject, Noon)], Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task No_deletes_both_files_and_offers_the_next_most_recent_first()
    {
        AddBackup("old", Path.Combine(_fixture.Folder, "viejo.fursing"), savedAt: Noon);
        AddBackup("new", Path.Combine(_fixture.Folder, "nuevo.fursing"), savedAt: Noon.AddHours(1));
        AddBackup("mid", Path.Combine(_fixture.Folder, "medio.fursing"), savedAt: Noon.AddMinutes(30));
        Dialogs.Confirmations.Enqueue(false);
        Dialogs.Confirmations.Enqueue(false);
        Dialogs.Confirmations.Enqueue(false);

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Equal(
            [
                Expected("nuevo", Noon.AddHours(1)),
                Expected("medio", Noon.AddMinutes(30)),
                Expected("viejo", Noon),
            ],
            Dialogs.ConfirmMessages);
        Assert.Empty(_backups.ProjectFiles());
        Assert.Empty(_backups.SidecarFiles());
    }

    // ---- Aceptar ----

    [Fact]
    public async Task Yes_loads_the_backup_as_a_dirty_project_with_its_original_path()
    {
        var audio = _fixture.CreateFile("cancion.mp3");
        var original = Path.Combine(_fixture.Folder, "orig.fursing");
        AddBackup("a", original, audio: audio);
        Dialogs.Confirmations.Enqueue(true);
        var shellCalls = _fixture.Shell.Calls.Count;

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Equal("Canción", Vm.Title);
        Assert.Equal("Artista", Vm.Artist);
        Assert.Equal("Álbum", Vm.Album);
        Assert.Equal(2, Vm.Lyrics.Lines.Count);
        Assert.Equal(1000, Vm.Document.Project.Lines[0].Words[0].StartMs);
        Assert.Equal([audio], _fixture.Player.LoadRequests);
        Assert.True(Vm.HasAudio);
        Assert.Equal(original, Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusRecovered, Vm.StatusText);
        Assert.Empty(Vm.RecentProjects);
        Assert.Equal(shellCalls, _fixture.Shell.Calls.Count);
        Assert.False(Vm.IsWelcomeVisible);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Yes_applies_the_style_of_the_backup()
    {
        var project = ViewModelFixture.CreateProject(null);
        project.Style.FontSize = 40;
        _backups.WriteBackup("a", project, null, DeadProcess, Noon);
        Dialogs.Confirmations.Enqueue(true);

        await Vm.OfferRecoveryAsync();

        Assert.Equal(40, Vm.Document.Project.Style.FontSize);
    }

    [Fact]
    public async Task Yes_on_an_untitled_backup_leaves_the_document_without_a_file()
    {
        AddBackup("a");
        Dialogs.Confirmations.Enqueue(true);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Null(Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Yes_protects_the_content_with_own_files_and_deletes_the_recovered_ones()
    {
        AddBackup("a");
        Dialogs.Confirmations.Enqueue(true);

        await Vm.OfferRecoveryAsync();

        var own = Assert.Single(_backups.ProjectFiles());
        Assert.NotEqual(_backups.ProjectOf("a"), own);
        Assert.Single(_backups.SidecarFiles());
        Assert.False(File.Exists(_backups.ProjectOf("a")));
        Assert.False(File.Exists(_backups.SidecarOf("a")));
    }

    [Fact]
    public async Task Backups_not_yet_offered_stay_after_a_yes()
    {
        AddBackup("new", savedAt: Noon.AddHours(1));
        AddBackup("old", savedAt: Noon);
        Dialogs.Confirmations.Enqueue(true);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Single(Dialogs.ConfirmMessages);
        Assert.True(File.Exists(_backups.ProjectOf("old")));
        Assert.True(File.Exists(_backups.SidecarOf("old")));
        Assert.False(File.Exists(_backups.ProjectOf("new")));
    }

    // ---- Qué se ignora ----

    [Fact]
    public async Task A_running_owners_backup_is_neither_offered_nor_deleted()
    {
        AddBackup("a", pid: RunningProcess);

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.True(File.Exists(_backups.ProjectOf("a")));
        Assert.True(File.Exists(_backups.SidecarOf("a")));
    }

    [Fact]
    public async Task This_instances_own_files_are_ignored()
    {
        Vm.Title = "Algo";
        Vm.AutosaveNow();
        var ownProject = Assert.Single(_backups.ProjectFiles());
        Vm.Document.Replace(new KaraokeProject(), null, dirty: false);
        Vm.IsAutosaveOwnerRunning = _ => false;

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.True(File.Exists(ownProject));
    }

    [Fact]
    public async Task A_project_without_sidecar_is_offered_as_untitled_with_its_write_time()
    {
        AddBackup("a");
        File.Delete(_backups.SidecarOf("a"));
        var written = new DateTime(2026, 3, 2, 9, 30, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_backups.ProjectOf("a"), written);
        Dialogs.Confirmations.Enqueue(false);

        await Vm.OfferRecoveryAsync();

        Assert.Equal([Expected(Strings.UntitledProject, written)], Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task A_project_with_an_unreadable_sidecar_is_offered_as_untitled()
    {
        AddBackup("a", Path.Combine(_fixture.Folder, "orig.fursing"));
        File.WriteAllText(_backups.SidecarOf("a"), "no es json");
        var written = new DateTime(2026, 3, 2, 9, 30, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_backups.ProjectOf("a"), written);
        Dialogs.Confirmations.Enqueue(true);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Equal([Expected(Strings.UntitledProject, written)], Dialogs.ConfirmMessages);
        Assert.Null(Vm.Document.FilePath);
    }

    [Fact]
    public async Task A_sidecar_without_project_of_a_dead_owner_is_deleted_silently()
    {
        _backups.WriteSidecar("a", null, DeadProcess, Noon);

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Empty(_backups.SidecarFiles());
    }

    [Fact]
    public async Task A_sidecar_without_project_of_a_running_owner_is_left_alone()
    {
        _backups.WriteSidecar("a", null, RunningProcess, Noon);

        Assert.False(await Vm.OfferRecoveryAsync());

        Assert.Single(_backups.SidecarFiles());
    }

    [Fact]
    public async Task An_unreadable_project_is_deleted_without_asking()
    {
        _backups.WriteSidecar("bad", null, DeadProcess, Noon.AddHours(1));
        File.WriteAllText(_backups.ProjectOf("bad"), "esto no es json");
        AddBackup("good", savedAt: Noon);
        Dialogs.Confirmations.Enqueue(false);

        await Vm.OfferRecoveryAsync();

        Assert.Single(Dialogs.ConfirmMessages);
        Assert.Empty(_backups.ProjectFiles());
        Assert.Empty(_backups.SidecarFiles());
        Assert.Empty(Dialogs.Errors);
    }

    // ---- Al abrir un archivo concreto ----

    [Fact]
    public async Task With_an_opening_path_only_that_files_backups_are_considered()
    {
        var target = Path.Combine(_fixture.Folder, "Objetivo.fursing");
        AddBackup("mine", target.ToUpperInvariant(), savedAt: Noon);
        AddBackup("other", Path.Combine(_fixture.Folder, "otro.fursing"), savedAt: Noon.AddHours(1));
        AddBackup("untitled", savedAt: Noon.AddHours(2));
        Dialogs.Confirmations.Enqueue(false);

        Assert.False(await Vm.OfferRecoveryAsync(target));

        Assert.Equal([Expected("OBJETIVO", Noon)], Dialogs.ConfirmMessages);
        Assert.False(File.Exists(_backups.ProjectOf("mine")));
        Assert.True(File.Exists(_backups.ProjectOf("other")));
        Assert.True(File.Exists(_backups.SidecarOf("other")));
        Assert.True(File.Exists(_backups.ProjectOf("untitled")));
        Assert.True(File.Exists(_backups.SidecarOf("untitled")));
    }

    // ---- Copia adoptada: los archivos propios no pudieron escribirse ----

    private async Task<string[]> RecoverWithBlockedOwnProject()
    {
        AddBackup("a");
        Directory.CreateDirectory(Vm.OwnProjectPath);
        Dialogs.Confirmations.Enqueue(true);
        Assert.True(await Vm.OfferRecoveryAsync());
        return [_backups.ProjectOf("a"), _backups.SidecarOf("a")];
    }

    [Fact]
    public async Task A_recovered_backup_stays_while_the_own_files_could_not_be_written()
    {
        var recovered = await RecoverWithBlockedOwnProject();

        Assert.All(recovered, path => Assert.True(File.Exists(path)));
    }

    [Fact]
    public async Task The_first_autosave_that_writes_deletes_the_adopted_backup()
    {
        var recovered = await RecoverWithBlockedOwnProject();
        Directory.Delete(Vm.OwnProjectPath);

        Vm.AutosaveNow();

        Assert.All(recovered, path => Assert.False(File.Exists(path)));
        Assert.Equal(2, _backups.ProjectFiles().Length + _backups.SidecarFiles().Length);
    }

    [Fact]
    public async Task Save_deletes_the_adopted_backup()
    {
        var recovered = await RecoverWithBlockedOwnProject();
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "s.fursing"));

        Vm.SaveCommand.Execute(null);

        Assert.All(recovered, path => Assert.False(File.Exists(path)));
    }

    [Fact]
    public async Task New_deletes_the_adopted_backup()
    {
        var recovered = await RecoverWithBlockedOwnProject();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Vm.NewCommand.Execute(null);

        Assert.All(recovered, path => Assert.False(File.Exists(path)));
    }

    [Fact]
    public async Task Opening_a_project_deletes_the_adopted_backup()
    {
        var recovered = await RecoverWithBlockedOwnProject();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));

        Assert.All(recovered, path => Assert.False(File.Exists(path)));
    }

    [Fact]
    public async Task A_confirmed_close_deletes_the_adopted_backup()
    {
        var recovered = await RecoverWithBlockedOwnProject();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Assert.True(Vm.ConfirmClose());

        Assert.All(recovered, path => Assert.False(File.Exists(path)));
    }

    [Fact]
    public async Task Leftovers_of_an_interrupted_write_go_with_a_declined_backup()
    {
        AddBackup("a");
        File.WriteAllText(_backups.SidecarOf("a") + ".tmp", "a medias");
        Dialogs.Confirmations.Enqueue(false);

        await Vm.OfferRecoveryAsync();

        Assert.Empty(Directory.GetFiles(_backups.Path));
    }

    // ---- Aceptar una copia con problemas ----

    [Fact]
    public async Task A_backup_whose_audio_is_missing_asks_the_usual_relink_question()
    {
        AddBackup("a", audio: Path.Combine(_fixture.Folder, "falta.mp3"));
        Dialogs.Confirmations.Enqueue(true);
        Dialogs.Confirmations.Enqueue(false);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Equal(2, Dialogs.ConfirmMessages.Count);
        Assert.True(Vm.IsAudioMissing);
        Assert.Equal(Strings.StatusRecovered, Vm.StatusText);
    }

    [Fact]
    public async Task A_backup_with_incoherent_timings_is_loaded_normalised()
    {
        var project = ViewModelFixture.CreateProject(null);
        project.Lines[0].Words[0].EndMs = null;
        _backups.WriteBackup("a", project, null, DeadProcess, Noon);
        Dialogs.Confirmations.Enqueue(true);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.NotNull(Vm.Document.Project.Lines[0].Words[0].EndMs);
        Assert.Equal(Strings.StatusRecovered, Vm.StatusText);
    }

    [Fact]
    public async Task With_an_opening_path_an_unreadable_backup_of_another_file_is_left_untouched()
    {
        Directory.CreateDirectory(_backups.Path);
        File.WriteAllText(_backups.ProjectOf("bad"), "esto no es json");
        _backups.WriteSidecar("bad", Path.Combine(_fixture.Folder, "otro.fursing"), DeadProcess, Noon);

        Assert.False(await Vm.OfferRecoveryAsync(Path.Combine(_fixture.Folder, "este.fursing")));

        Assert.True(File.Exists(_backups.ProjectOf("bad")));
        Assert.True(File.Exists(_backups.SidecarOf("bad")));
    }
}
