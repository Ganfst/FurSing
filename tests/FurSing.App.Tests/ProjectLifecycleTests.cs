using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests;

public sealed class ProjectLifecycleTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private FakeDialogService Dialogs => _fixture.Dialogs;

    private FakeAudioPlayer Player => _fixture.Player;

    private MainViewModel Vm => _fixture.ViewModel;

    public void Dispose() => _fixture.Dispose();

    // ---- Título de la ventana y estado de cambios ----

    [Fact]
    public void New_session_is_untitled_and_clean()
    {
        Assert.Equal("Sin título - FurSing", Vm.WindowTitle);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusReady, Vm.StatusText);
    }

    [Fact]
    public void Dirty_project_shows_an_asterisk_and_notifies_the_title()
    {
        var changed = new List<string?>();
        Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Vm.Title = "Algo";

        Assert.Equal("*Sin título - FurSing", Vm.WindowTitle);
        Assert.Contains(nameof(Vm.WindowTitle), changed);
    }

    [Fact]
    public void Saved_project_is_named_after_its_file()
    {
        Vm.Title = "Algo";
        Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "mi canción.fursing"));

        Assert.True(Vm.TrySave());

        Assert.Equal("mi canción - FurSing", Vm.WindowTitle);
    }

    [Fact]
    public void Metadata_edits_write_through_to_the_project_and_mark_dirty()
    {
        Vm.Title = "Titulo";
        Vm.Artist = "Artista";
        Vm.Album = "Album";

        var metadata = Vm.Document.Project.Metadata;
        Assert.Equal("Titulo", metadata.Title);
        Assert.Equal("Artista", metadata.Artist);
        Assert.Equal("Album", metadata.Album);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Seeking_never_marks_the_project_dirty()
    {
        await Vm.OpenProjectAsync(_fixture.SaveProject(
            ViewModelFixture.CreateProject(_fixture.CreateFile("a.mp3"))));

        Vm.PositionSeconds = 12;

        Assert.Contains(TimeSpan.FromSeconds(12), Player.PositionSets);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Nuevo ----

    [Fact]
    public async Task New_resets_the_session_and_leaves_a_clean_untitled_project()
    {
        var audio = _fixture.CreateFile("a.mp3");
        await Vm.OpenFilesAsync([audio]);
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Vm.NewProject();

        Assert.False(Vm.Document.IsDirty);
        Assert.Null(Vm.Document.FilePath);
        Assert.Null(Vm.Document.Project.Audio);
        Assert.Equal("", Vm.Title);
        Assert.False(Vm.HasAudio);
        Assert.Equal("", Vm.AudioFileName);
        Assert.Equal(0, Vm.DurationSeconds);
        Assert.Empty(Vm.Lyrics.Lines);
        Assert.Equal(Strings.StatusNewProject, Vm.StatusText);
        Assert.Equal("Sin título - FurSing", Vm.WindowTitle);
    }

    [Fact]
    public void New_with_a_dirty_project_and_Cancel_changes_nothing()
    {
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        Vm.NewProject();

        Assert.Equal("Algo", Vm.Title);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(0, Vm.Document.Version);
    }

    [Fact]
    public async Task New_unloads_the_audio_before_the_position_is_reset()
    {
        var audio = _fixture.CreateFile("a.mp3");
        await Vm.OpenFilesAsync([audio]);
        Vm.PositionSeconds = 30;
        Player.Calls.Clear();
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Vm.NewProject();

        Assert.Equal("Unload", Player.Calls[0]);
        Assert.DoesNotContain("SetPosition", Player.Calls);
        Assert.Equal(0, Vm.PositionSeconds);
    }

    // ---- Guardar ----

    [Fact]
    public void Save_without_a_path_asks_for_one_and_writes_the_file()
    {
        Vm.Title = "Algo";
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);

        Assert.True(Vm.TrySave());

        Assert.True(File.Exists(path));
        Assert.Equal(path, Vm.Document.FilePath);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusSaved, Vm.StatusText);
        Assert.Equal("Algo", ProjectFile.Load(path).Metadata.Title);
    }

    [Fact]
    public void Save_with_a_path_overwrites_without_asking()
    {
        Vm.Title = "Uno";
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);
        Vm.TrySave();

        Vm.Title = "Dos";
        Assert.True(Vm.TrySave());

        Assert.Single(Dialogs.SavePickCalls);
        Assert.Equal("Dos", ProjectFile.Load(path).Metadata.Title);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void Cancelling_the_save_dialog_changes_nothing()
    {
        Vm.Title = "Algo";
        Dialogs.ProjectSavePicks.Enqueue(null);

        Assert.False(Vm.TrySave());

        Assert.Null(Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public void A_failing_save_shows_an_error_and_leaves_path_and_dirty_flag_untouched()
    {
        Vm.Title = "Algo";
        var unreachable = Path.Combine(_fixture.Folder, "no existe", "demo.fursing");
        Dialogs.ProjectSavePicks.Enqueue(unreachable);

        Assert.False(Vm.TrySave());

        Assert.Null(Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
        var error = Assert.Single(Dialogs.Errors);
        Assert.Equal(string.Format(Strings.ProjectSaveFailed, unreachable), error);
    }

    [Fact]
    public void A_failing_save_over_an_existing_path_keeps_that_path()
    {
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Vm.Title = "Uno";
        Dialogs.ProjectSavePicks.Enqueue(path);
        Vm.TrySave();
        Vm.Title = "Dos";

        // Un directorio con el nombre del archivo impide sustituirlo.
        File.Delete(path);
        Directory.CreateDirectory(path);

        Assert.False(Vm.TrySave());

        Assert.Equal(path, Vm.Document.FilePath);
        Assert.True(Vm.Document.IsDirty);
        Assert.Single(Dialogs.Errors);
    }

    // ---- Guardar como ----

    [Fact]
    public void SaveAs_suggests_artist_and_title_and_starts_in_the_default_folder()
    {
        Vm.Artist = "Ana / Luis";
        Vm.Title = "Mi: canción";
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        var call = Assert.Single(Dialogs.SavePickCalls);
        Assert.Equal("Ana _ Luis - Mi_ canción", call.SuggestedName);
        Assert.Equal(Vm.DefaultProjectsFolder, call.InitialDirectory);
        Assert.True(Directory.Exists(Vm.DefaultProjectsFolder));
    }

    [Fact]
    public void SaveAs_suggests_the_title_alone_when_there_is_no_artist()
    {
        Vm.Title = "Solo título";
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        Assert.Equal("Solo título", Dialogs.SavePickCalls[0].SuggestedName);
    }

    [Fact]
    public async Task SaveAs_suggests_the_audio_file_name_when_there_is_no_title()
    {
        await Vm.OpenFilesAsync([_fixture.CreateFile("Mi Tema.mp3")]);
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        Assert.Equal("Mi Tema", Dialogs.SavePickCalls[0].SuggestedName);
    }

    [Fact]
    public void SaveAs_suggests_Sin_titulo_for_an_empty_project()
    {
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        Assert.Equal("Sin título", Dialogs.SavePickCalls[0].SuggestedName);
    }

    [Fact]
    public void SaveAs_starts_in_the_folder_of_the_current_file()
    {
        var first = Path.Combine(_fixture.Folder, "sub", "demo.fursing");
        Directory.CreateDirectory(Path.GetDirectoryName(first)!);
        Vm.Title = "Algo";
        Dialogs.ProjectSavePicks.Enqueue(first);
        Vm.TrySave();
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        Assert.Equal(Path.GetDirectoryName(first), Dialogs.SavePickCalls[1].InitialDirectory);
    }

    [Fact]
    public void SaveAs_passes_no_directory_when_the_default_folder_cannot_be_created()
    {
        // Un archivo ocupa el lugar de la carpeta por defecto.
        Vm.DefaultProjectsFolder = _fixture.CreateFile("ocupado");
        Dialogs.ProjectSavePicks.Enqueue(null);

        Vm.TrySaveAs();

        Assert.Null(Dialogs.SavePickCalls[0].InitialDirectory);
    }

    [Fact]
    public void SaveAs_to_a_new_path_changes_the_document_path()
    {
        Vm.Title = "Algo";
        var path = Path.Combine(_fixture.Folder, "otro.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);

        Assert.True(Vm.TrySaveAs());

        Assert.Equal(path, Vm.Document.FilePath);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Confirmar descarte y cierre ----

    [Fact]
    public void ConfirmDiscardChanges_is_true_without_asking_when_clean()
    {
        Assert.True(Vm.ConfirmDiscardChanges());
        Assert.Empty(Dialogs.SaveChangesAsked);
    }

    [Fact]
    public void ConfirmDiscardChanges_with_DontSave_continues_and_keeps_the_changes_dirty()
    {
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);

        Assert.True(Vm.ConfirmDiscardChanges());

        Assert.Equal(["Sin título"], Dialogs.SaveChangesAsked);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public void ConfirmDiscardChanges_with_Cancel_stops()
    {
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Cancel);

        Assert.False(Vm.ConfirmDiscardChanges());
    }

    [Fact]
    public void ConfirmDiscardChanges_with_Save_saves_and_continues()
    {
        Vm.Title = "Algo";
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Save);
        Dialogs.ProjectSavePicks.Enqueue(path);

        Assert.True(Vm.ConfirmDiscardChanges());

        Assert.True(File.Exists(path));
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void ConfirmDiscardChanges_with_Save_and_a_cancelled_dialog_stops()
    {
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Save);
        Dialogs.ProjectSavePicks.Enqueue(null);

        Assert.False(Vm.ConfirmDiscardChanges());
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public void ConfirmClose_is_true_when_clean()
    {
        Assert.True(Vm.ConfirmClose());
    }

    [Theory]
    [InlineData(SaveChangesChoice.DontSave, true)]
    [InlineData(SaveChangesChoice.Cancel, false)]
    public void ConfirmClose_follows_the_answer_about_unsaved_changes(SaveChangesChoice choice, bool expected)
    {
        Vm.Title = "Algo";
        Dialogs.SaveChoices.Enqueue(choice);

        Assert.Equal(expected, Vm.ConfirmClose());
    }

    [Fact]
    public void ConfirmClose_with_Save_saves_first()
    {
        Vm.Title = "Algo";
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.Save);
        Dialogs.ProjectSavePicks.Enqueue(path);

        Assert.True(Vm.ConfirmClose());
        Assert.True(File.Exists(path));
    }

    // ---- Editor de letra ----

    [Fact]
    public void Editing_the_lyrics_marks_the_project_dirty_and_shows_the_lines()
    {
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\n\nadiós", "es"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.True(Vm.Document.IsDirty);
        Assert.True(Vm.HasLyrics);
        Assert.Equal(2, Vm.Lyrics.Lines.Count);
        Assert.True(Vm.Lyrics.Lines[1].HasGapBefore);
    }

    [Fact]
    public void Cancelling_the_lyrics_editor_changes_nothing()
    {
        Dialogs.LyricsResults.Enqueue(null);

        Vm.EditLyricsCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
        Assert.False(Vm.HasLyrics);
    }

    [Fact]
    public void Accepting_the_lyrics_editor_without_changes_keeps_the_timings_and_the_clean_state()
    {
        var project = ViewModelFixture.CreateProject(null);
        Vm.Document.Replace(project, null, dirty: false);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós luna", "en"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(1000, Vm.Document.Project.Lines[0].Words[0].StartMs);
    }

    [Fact]
    public void Changing_only_the_language_marks_dirty_and_keeps_the_timings()
    {
        var project = ViewModelFixture.CreateProject(null);
        Vm.Document.Replace(project, null, dirty: false);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós luna", "es"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.True(Vm.Document.IsDirty);
        Assert.Equal("es", Vm.Document.Project.Language);
        Assert.Equal(1000, Vm.Document.Project.Lines[0].Words[0].StartMs);
    }

    // ---- Audio ----

    [Fact]
    public async Task Choosing_an_audio_loads_it_and_marks_the_project_dirty()
    {
        var audio = _fixture.CreateFile("a.mp3");
        Dialogs.AudioPicks.Enqueue(audio);

        await Vm.ChooseAudioCommand.ExecuteAsync(null);

        Assert.True(Vm.HasAudio);
        Assert.Equal("a.mp3", Vm.AudioFileName);
        Assert.Equal(60, Vm.DurationSeconds);
        Assert.Equal(audio, Vm.Document.Project.Audio!.Path);
        Assert.Equal(60000, Vm.Document.Project.Audio.DurationMs);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task An_undecodable_audio_shows_an_error_and_changes_nothing()
    {
        Player.LoadException = new InvalidDataException();
        Dialogs.AudioPicks.Enqueue(_fixture.CreateFile("a.mp3"));

        await Vm.ChooseAudioCommand.ExecuteAsync(null);

        Assert.Single(Dialogs.Errors);
        Assert.False(Vm.HasAudio);
        Assert.Null(Vm.Document.Project.Audio);
        Assert.False(Vm.Document.IsDirty);
        Assert.False(Vm.IsLoadingAudio);
    }

    [Fact]
    public void Commands_are_disabled_while_syncing()
    {
        Vm.IsSyncing = true;

        Assert.False(Vm.NewCommand.CanExecute(null));
        Assert.False(Vm.OpenCommand.CanExecute(null));
        Assert.False(Vm.SaveCommand.CanExecute(null));
        Assert.False(Vm.SaveAsCommand.CanExecute(null));
        Assert.False(Vm.ChooseAudioCommand.CanExecute(null));
        Assert.False(Vm.EditLyricsCommand.CanExecute(null));
    }
}
