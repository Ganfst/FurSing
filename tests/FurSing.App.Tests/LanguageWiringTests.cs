using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Rendering;

namespace FurSing.App.Tests;

public sealed class LanguageWiringTests : ViewModelTestBase
{
    private static readonly string OriginalText = "Hola mundo\nadiós luna".ReplaceLineEndings();

    private List<string?> RaisedProperties()
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        return raised;
    }

    // ---- Qué recibe el editor ----

    [Fact]
    public async Task Editing_existing_lyrics_passes_the_project_languages_and_no_detection()
    {
        await OpenAsync(project => project.Languages = ["en", "fr"]);
        Dialogs.LyricsResults.Enqueue(null);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([["en", "fr"]], Dialogs.EditLyricsLanguageLists);
        Assert.Equal([false], Dialogs.EditLyricsDetectAutomatically);
    }

    [Fact]
    public void Writing_lyrics_in_an_empty_project_passes_detection()
    {
        Dialogs.LyricsResults.Enqueue(null);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([["es"]], Dialogs.EditLyricsLanguageLists);
        Assert.Equal([true], Dialogs.EditLyricsDetectAutomatically);
    }

    [Fact]
    public async Task A_txt_dropped_over_existing_lyrics_passes_detection()
    {
        await OpenAsync(synced: true);
        var file = Fixture.CreateFile("letra.txt", "Otra cosa\nmuy distinta");
        Dialogs.LyricsResults.Enqueue(null);

        await Vm.OpenFilesAsync([file]);

        Assert.Equal([true], Dialogs.EditLyricsDetectAutomatically);
    }

    [Fact]
    public async Task A_txt_dropped_on_an_untouched_project_passes_detection()
    {
        var file = Fixture.CreateFile("letra.txt", "Una letra nueva\npara cantar");
        Dialogs.LyricsResults.Enqueue(null);

        await Vm.OpenFilesAsync([file]);

        Assert.Equal([true], Dialogs.EditLyricsDetectAutomatically);
        Assert.Equal([["es"]], Dialogs.EditLyricsLanguageLists);
    }

    [Fact]
    public async Task Declining_to_lose_timings_reopens_with_the_users_languages_and_no_detection()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Otra cosa\nmuy distinta", ["fr", "de"]));
        Dialogs.LyricsResults.Enqueue(null);
        Dialogs.Confirmations.Enqueue(false);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([["en"], ["fr", "de"]], Dialogs.EditLyricsLanguageLists);
        Assert.Equal([false, false], Dialogs.EditLyricsDetectAutomatically);
    }

    // ---- Qué hace con el resultado ----

    [Fact]
    public async Task Other_languages_with_the_same_text_change_only_the_languages()
    {
        await OpenAsync(synced: true);
        var lines = Vm.Document.Project.Lines;
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "demo.fursing"));
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(OriginalText, ["en", "es"]));
        var raised = RaisedProperties();

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal(["en", "es"], Vm.Document.Project.Languages);
        Assert.True(Vm.Document.IsDirty);
        Assert.Same(lines, Vm.Document.Project.Lines);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Contains(nameof(MainViewModel.ProjectLanguages), raised);
        Assert.Equal(["en", "es"], Vm.ProjectLanguages);
    }

    [Fact]
    public async Task The_same_text_and_languages_change_nothing()
    {
        await OpenAsync(synced: true);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "demo.fursing"));
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(OriginalText, ["en"]));

        Vm.EditLyricsCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task The_same_languages_in_another_order_change_the_main_one()
    {
        await OpenAsync(project => project.Languages = ["es", "en"], synced: true);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "demo.fursing"));
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(OriginalText, ["en", "es"]));

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal(["en", "es"], Vm.Document.Project.Languages);
        Assert.Equal("en", Vm.Document.Project.Language);
        Assert.True(Vm.Document.IsDirty);
    }

    // ---- ProjectLanguages ----

    [Fact]
    public async Task Opening_a_project_with_two_languages_raises_ProjectLanguages()
    {
        var raised = RaisedProperties();

        await OpenAsync(project => project.Languages = ["ja", "en"]);

        Assert.Contains(nameof(MainViewModel.ProjectLanguages), raised);
        Assert.Equal(["ja", "en"], Vm.ProjectLanguages);
    }

    [Fact]
    public async Task A_new_project_goes_back_to_spanish_and_raises_ProjectLanguages()
    {
        await OpenAsync(project => project.Languages = ["ja", "en"]);
        var raised = RaisedProperties();

        Vm.NewProject();

        Assert.Contains(nameof(MainViewModel.ProjectLanguages), raised);
        Assert.Equal(["es"], Vm.ProjectLanguages);
    }

    // ---- Copias de seguridad de la versión 1 ----

    [Fact]
    public async Task A_backup_written_in_format_version_1_is_recovered_through_the_migration()
    {
        var backups = new BackupFolder(Path.Combine(Fixture.Folder, "auto"));
        Vm.AutosaveFolder = backups.Path;
        Directory.CreateDirectory(backups.Path);
        File.WriteAllText(backups.ProjectOf("v1"), """{ "formatVersion": 1, "language": "fr" }""");
        backups.WriteSidecar("v1", null, 1111, new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc));
        Vm.IsAutosaveOwnerRunning = _ => false;
        Dialogs.Confirmations.Enqueue(true);

        Assert.True(await Vm.OfferRecoveryAsync());

        Assert.Equal(["fr"], Vm.ProjectLanguages);
    }

    // ---- Criterio de aceptación del hito ----

    [Fact]
    public async Task A_song_in_two_languages_stores_both_and_a_fresh_open_restores_them()
    {
        const string lyrics = """
            Caminando por la calle con mi corazón
            No me dejes solo en esta ciudad
            Quiero volver a verte esta noche
            Hoy el cielo se llena de estrellas
            Y yo sigo pensando en ti
            Oh baby, I want you tonight
            Dance with me under the moonlight
            Oh baby, I want you tonight
            Dance with me under the moonlight
            Mañana será otro día para mí
            Oh baby, I want you tonight
            Dance with me under the moonlight
            """;
        var editor = new LyricsEditorViewModel(lyrics, ["es"], detectAutomatically: true);
        editor.Commit();
        Assert.Equal(["es", "en"], editor.SelectedCodes);

        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(editor.Text, editor.SelectedCodes));
        Vm.EditLyricsCommand.Execute(null);
        Assert.Equal(["es", "en"], Vm.ProjectLanguages);

        var path = Path.Combine(Fixture.Folder, "dos-idiomas.fursing");
        Vm.Document.Project.Audio = null;
        ProjectFile.Save(Vm.Document.Project, path);
        Vm.Document.MarkSaved(path);

        using var other = new ViewModelFixture();
        await other.ViewModel.OpenProjectAsync(path);

        Assert.Equal(["es", "en"], other.ViewModel.ProjectLanguages);
    }

    // ---- Las fuentes del proyecto llegan a la exportación ----

    [Fact]
    public async Task The_export_draws_with_the_languages_of_the_project()
    {
        var project = new KaraokeProject
        {
            Languages = ["zh"],
            Lines = LyricsParser.Parse("直骨刃 直骨刃"),
            Style = { PageIn = PageTransition.None, PageOut = PageTransition.None },
        };
        foreach (var word in project.Lines[0].Words)
        {
            word.StartMs = 0;
            word.EndMs = 500;
        }

        var exporter = new FakeVideoExporter { FrameIndexes = [0] };
        var export = new ExportViewModel(
            project, "audio.mp3", 60000, null, null, null, exporter, Dialogs, "ffmpeg.exe", "libx264", null,
            () => new NoSleep())
        {
            SelectedResolution = new ResolutionOption(1280, 720),
            OutputPath = Path.Combine(Fixture.Folder, "salida.mp4"),
        };

        await export.StartCommand.ExecuteAsync(null);

        Assert.True(export.IsCompleted);
        byte[] expected;
        using (var renderer = new FrameRenderer(1280, 720) { LanguageHints = ["zh"] })
        {
            expected = new byte[1280 * 720 * 4];
            renderer.Render(project.Lines, project.Style, 0, expected);
        }

        // Con otra variante regional los mismos ideogramas se dibujan distinto: sin ese contraste la prueba no vería el enlace.
        byte[] otherVariant;
        using (var renderer = new FrameRenderer(1280, 720) { LanguageHints = ["ja"] })
        {
            otherVariant = new byte[1280 * 720 * 4];
            renderer.Render(project.Lines, project.Style, 0, otherVariant);
        }

        Assert.NotEqual(expected, otherVariant);
        Assert.Equal(expected, exporter.Frames[0]);
    }

    private sealed class NoSleep : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
