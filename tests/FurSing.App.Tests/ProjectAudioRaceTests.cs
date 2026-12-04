using System.Runtime.InteropServices;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests;

/// <summary>Cargas de audio que se solapan con otras operaciones, fallos de carga, duraciones y guardado.</summary>
public sealed class ProjectAudioRaceTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private FakeDialogService Dialogs => _fixture.Dialogs;

    private FakeAudioPlayer Player => _fixture.Player;

    private MainViewModel Vm => _fixture.ViewModel;

    public void Dispose() => _fixture.Dispose();

    // ---- Audio y letra soltados juntos mientras otra operación cambia el proyecto ----

    [Fact]
    public async Task New_while_the_audio_of_an_audio_and_txt_drop_is_loading_does_not_open_the_lyric_editor()
    {
        Player.Hold();
        var loading = Vm.OpenFilesAsync([_fixture.CreateFile("a.mp3"), _fixture.CreateFile("letra.txt", "Hola mundo")]);

        Vm.NewProject();
        await loading;

        Assert.Equal(0, Dialogs.EditLyricsCalls);
        Assert.Empty(Dialogs.Errors);
        Assert.False(Vm.HasLyrics);
    }

    [Fact]
    public async Task New_while_a_load_that_ignores_cancellation_finishes_does_not_open_the_lyric_editor()
    {
        Player.IgnoreCancellation = true;
        Player.Hold();
        var loading = Vm.OpenFilesAsync([_fixture.CreateFile("a.mp3"), _fixture.CreateFile("letra.txt", "Hola mundo")]);

        Vm.NewProject();
        Player.CompleteLoad();
        await loading;

        Assert.Equal(0, Dialogs.EditLyricsCalls);
        Assert.False(Vm.HasAudio);
    }

    [Fact]
    public async Task Opening_another_project_while_the_audio_of_a_drop_is_loading_does_not_open_the_lyric_editor()
    {
        var other = _fixture.SaveProject(ViewModelFixture.CreateProject(null), "otro.fursing");
        Player.Hold();
        var loading = Vm.OpenFilesAsync([_fixture.CreateFile("a.mp3"), _fixture.CreateFile("letra.txt", "Hola mundo")]);

        await Vm.OpenProjectAsync(other);
        await loading;

        Assert.Equal(0, Dialogs.EditLyricsCalls);
        Assert.Equal(other, Vm.Document.FilePath);
        Assert.Empty(Dialogs.Errors);
    }

    // ---- Carga propia de un proyecto adelantada por otra carga ----

    private string SaveProjectWithAudio(string audioName, bool synced = false)
    {
        var audio = _fixture.CreateFile(audioName);
        return _fixture.SaveProject(ViewModelFixture.CreateProject(audio, synced));
    }

    [Fact]
    public async Task A_failing_audio_chosen_while_a_project_audio_is_loading_keeps_the_project_and_flags_the_missing_audio()
    {
        var path = SaveProjectWithAudio("a.mp3");
        var other = _fixture.CreateFile("b.mp3");
        Player.Hold();
        Player.NextLoadExceptions.Enqueue(new InvalidDataException());
        Dialogs.AudioPicks.Enqueue(other);

        var opening = Vm.OpenProjectAsync(path);
        var choosing = Vm.ChooseAudioCommand.ExecuteAsync(null);
        await Task.WhenAll(opening, choosing);

        Assert.Equal(path, Vm.Document.FilePath);
        Assert.Equal(string.Format(Strings.AudioLoadFailed, "b.mp3"), Assert.Single(Dialogs.Errors));
        Assert.False(Vm.HasAudio);
        Assert.True(Vm.IsAudioMissing);
        Assert.Equal(string.Format(Strings.AudioMissingHint, "a.mp3"), Vm.AudioMissingText);
        Assert.Equal(string.Format(Strings.StatusOpened, "demo"), Vm.StatusText);
        Assert.False(Vm.IsLoadingAudio);
    }

    [Fact]
    public async Task A_successful_audio_chosen_while_a_project_audio_is_loading_becomes_the_audio_of_the_project()
    {
        var path = SaveProjectWithAudio("a.mp3");
        var other = _fixture.CreateFile("b.mp3");
        Player.Hold();
        Dialogs.AudioPicks.Enqueue(other);

        var opening = Vm.OpenProjectAsync(path);
        var choosing = Vm.ChooseAudioCommand.ExecuteAsync(null);
        await Task.WhenAll(opening, choosing);

        Assert.Equal(path, Vm.Document.FilePath);
        Assert.Equal(other, Vm.Document.Project.Audio!.Path);
        Assert.True(Vm.HasAudio);
        Assert.Equal("b.mp3", Vm.AudioFileName);
        Assert.False(Vm.IsAudioMissing);
        Assert.Empty(Dialogs.Errors);
        Assert.Equal(string.Format(Strings.StatusOpened, "demo"), Vm.StatusText);
        Assert.False(Vm.IsLoadingAudio);
    }

    // ---- Una carga que falla sobre un audio ya cargado ----

    [Fact]
    public async Task A_failing_replacement_keeps_the_audio_that_was_loaded_and_the_project_reference()
    {
        var path = SaveProjectWithAudio("a.mp3");
        await Vm.OpenProjectAsync(path);
        var audio = Vm.Document.Project.Audio!.Path;
        Player.NextLoadExceptions.Enqueue(new InvalidDataException());
        Dialogs.AudioPicks.Enqueue(_fixture.CreateFile("b.mp3"));

        await Vm.ChooseAudioCommand.ExecuteAsync(null);

        Assert.Equal(string.Format(Strings.AudioLoadFailed, "b.mp3"), Assert.Single(Dialogs.Errors));
        Assert.True(Vm.HasAudio);
        Assert.True(Player.HasAudio);
        Assert.Equal("a.mp3", Vm.AudioFileName);
        Assert.Equal(audio, Vm.Document.Project.Audio!.Path);
        Assert.False(Vm.Document.IsDirty);
        Assert.False(Vm.IsAudioMissing);
        Assert.False(Vm.IsLoadingAudio);
    }

    // ---- Excepciones de carga ----

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(NotSupportedException))]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(InvalidCastException))]
    [InlineData(typeof(OverflowException))]
    [InlineData(typeof(COMException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(InvalidDataException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(OutOfMemoryException))]
    public async Task A_load_that_throws_is_reported_as_a_load_failure_and_the_indicator_goes_off(Type exceptionType)
    {
        Player.LoadException = (Exception)Activator.CreateInstance(exceptionType)!;

        await Vm.OpenFilesAsync([_fixture.CreateFile("a.mp3")]);

        Assert.Equal(string.Format(Strings.AudioLoadFailed, "a.mp3"), Assert.Single(Dialogs.Errors));
        Assert.False(Vm.IsLoadingAudio);
        Assert.False(Vm.HasAudio);
        Assert.Null(Vm.Document.Project.Audio);
    }

    // ---- Duración distinta ----

    [Fact]
    public async Task Replacing_the_audio_of_a_synced_project_with_a_different_duration_asks_once_and_shows_no_mismatch()
    {
        var path = SaveProjectWithAudio("a.mp3", synced: true);
        await Vm.OpenProjectAsync(path);
        var other = _fixture.CreateFile("b.mp3");
        Player.NextLoadDuration = TimeSpan.FromSeconds(90);
        Dialogs.Confirmations.Enqueue(true);

        await Vm.OpenFilesAsync([other]);

        Assert.Equal(string.Format(Strings.ConfirmReplaceAudio, "a.mp3"), Assert.Single(Dialogs.ConfirmMessages));
        Assert.Empty(Dialogs.Errors);
        Assert.Equal(other, Vm.Document.Project.Audio!.Path);
        Assert.Equal(90000, Vm.Document.Project.Audio.DurationMs);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(1000, Vm.Document.Project.Lines[0].Words[0].StartMs);
    }

    [Fact]
    public async Task Relinking_the_audio_of_an_opened_synced_project_with_a_duration_over_500_ms_off_shows_the_mismatch()
    {
        var path = SaveProjectWithAudio("a.mp3", synced: true);
        Player.NextLoadDuration = TimeSpan.FromMilliseconds(61000);

        await Vm.OpenProjectAsync(path);

        Assert.Equal(string.Format(Strings.AudioDurationMismatch, "1:01", "1:00"), Assert.Single(Dialogs.Errors));
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.True(Vm.HasAudio);
    }

    // ---- Guardar con texto no válido ----

    [Fact]
    public void Saving_a_title_with_a_lone_surrogate_succeeds_and_the_file_can_be_read_back()
    {
        // ProjectFile.Save no rechaza un sustituto suelto: el escritor de JSON lo sustituye y el guardado termina bien.
        Vm.Title = "\uD83D";
        var path = Path.Combine(_fixture.Folder, "demo.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);

        var saved = Vm.TrySave();

        Assert.True(saved);
        Assert.Empty(Dialogs.Errors);
        Assert.Equal(path, Vm.Document.FilePath);
        Assert.False(Vm.Document.IsDirty);
        Assert.True(File.Exists(path));
        Assert.NotNull(ProjectFile.Load(path));
    }
}
