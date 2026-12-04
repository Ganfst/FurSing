using FurSing.App.Input;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests;

public sealed class SubtitleImportTests : ViewModelTestBase
{
    private const string Lrc =
        "[ti:Canción inventada]\n[ar:Grupo de prueba]\n[al:Disco corto]\n"
        + "[00:01.00]<00:01.00>sol <00:01.50>claro\n[00:03.00]<00:03.00>luna <00:03.50>nueva\n";

    private const string Srt = "1\n00:00:01,000 --> 00:00:02,000\nuno dos\n\n2\n00:00:03,000 --> 00:00:04,000\ntres\n";

    private string Write(string name, string content) => Fixture.CreateFile(name, content);

    private void Pick(string path) => Dialogs.SubtitlePicks.Enqueue(path);

    [Fact]
    public void Importing_into_an_empty_project_fills_lines_fields_and_status()
    {
        Pick(Write("a.lrc", Lrc));

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Equal(2, Vm.Lyrics.Lines.Count);
        Assert.True(Vm.HasLyrics);
        Assert.Equal("Canción inventada", Vm.Title);
        Assert.Equal("Grupo de prueba", Vm.Artist);
        Assert.Equal("Disco corto", Vm.Album);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(1000, Vm.Document.Project.Lines[0].Words[0].StartMs);
        Assert.Equal(string.Format(Strings.StatusSubtitlesImported, "a.lrc", 2, 4), Vm.StatusText);
        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public void A_file_without_usable_lines_shows_an_error_and_changes_nothing()
    {
        Pick(Write("vacio.srt", "esto no es un subtítulo\n"));
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Single(Dialogs.Errors);
        Assert.False(Vm.Document.IsDirty);
        Assert.False(Vm.HasLyrics);
    }

    [Fact]
    public async Task Existing_lyrics_ask_first_and_refusing_leaves_the_project_untouched()
    {
        await OpenAsync(synced: true);
        Pick(Write("b.srt", Srt));
        Dialogs.Confirmations.Enqueue(false);

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Equal([Strings.ConfirmImportSubtitlesTimings], Dialogs.ConfirmMessages);
        Assert.Equal("Hola", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Existing_unsynchronised_lyrics_do_not_mention_the_timings()
    {
        await OpenAsync();
        Pick(Write("b.srt", Srt));
        Dialogs.Confirmations.Enqueue(true);

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Equal([Strings.ConfirmImportSubtitles], Dialogs.ConfirmMessages);
        Assert.Equal("uno", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Fields_that_are_filled_stay_and_languages_are_kept_when_there_were_lyrics()
    {
        await OpenAsync();
        Vm.Title = "Mío";
        var languages = Vm.Document.Project.Languages.ToList();
        Pick(Write("a.lrc", Lrc));
        Dialogs.Confirmations.Enqueue(true);

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Equal("Mío", Vm.Title);
        Assert.Equal("Artista", Vm.Artist);
        Assert.Equal(languages, Vm.Document.Project.Languages);
    }

    [Fact]
    public void Subtitles_without_word_times_share_the_cue_and_report_the_skipped_entries()
    {
        Pick(Write("c.srt", Srt + "\n3\n00:00:09,000 --> 00:00:08,000\nmal\n"));

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Equal(string.Format(Strings.StatusSubtitlesSkipped, "c.srt", 2, 3, 1), Vm.StatusText);
    }

    [Fact]
    public void Cancelling_the_dialog_does_nothing()
    {
        Dialogs.SubtitlePicks.Enqueue(null);

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Single(Dialogs.SubtitlePickCalls);
        Assert.False(Vm.HasLyrics);
    }

    [Fact]
    public void An_unreadable_file_shows_the_read_error()
    {
        Pick(Path.Combine(Fixture.Folder, "no-existe.srt"));

        Vm.ImportSubtitlesCommand.Execute(null);

        Assert.Single(Dialogs.Errors);
    }

    [Fact]
    public async Task Dropping_a_subtitle_file_imports_it_and_a_txt_keeps_going_to_the_editor()
    {
        await Vm.OpenFilesAsync([Write("d.lrc", Lrc)]);

        Assert.Equal(2, Vm.Lyrics.Lines.Count);
        Assert.Empty(Dialogs.EditLyricsTexts);

        var other = Fixture;
        Dialogs.LyricsResults.Enqueue(null);
        Dialogs.Confirmations.Clear();
        await Vm.OpenFilesAsync([other.CreateFile("e.txt", "hola\n")]);
        Assert.Single(Dialogs.EditLyricsTexts);
    }

    [Fact]
    public void The_command_is_disabled_while_synchronising()
    {
        Assert.True(Vm.ImportSubtitlesCommand.CanExecute(null));

        Vm.IsSyncing = true;

        Assert.False(Vm.ImportSubtitlesCommand.CanExecute(null));
    }

    [Fact]
    public void Subtitle_extensions_are_recognised_without_txt()
    {
        foreach (var name in new[] { "a.srt", "a.VTT", "a.ass", "a.ssa", "a.lrc" })
            Assert.True(LyricsFiles.IsSubtitleFile(name), name);
        Assert.False(LyricsFiles.IsSubtitleFile("a.txt"));
    }

    [Fact]
    public async Task An_import_survives_save_and_load()
    {
        Pick(Write("a.lrc", Lrc));
        Vm.ImportSubtitlesCommand.Execute(null);
        var path = Path.Combine(Fixture.Folder, "importado.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);
        Assert.True(Vm.TrySave());

        var loaded = ProjectFile.Load(path);

        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal(1000, loaded.Lines[0].Words[0].StartMs);
        Assert.Equal("Canción inventada", loaded.Metadata.Title);
        await Vm.OpenProjectAsync(path);
        Assert.Equal(2, Vm.Lyrics.Lines.Count);
    }
}
