using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class LyricFlowTests : ViewModelTestBase
{
    // El texto que ve el editor usa el salto de línea de la plataforma.
    private static readonly string OriginalText = "Hola mundo\nadiós luna".ReplaceLineEndings();

    [Fact]
    public async Task A_typo_keeps_the_timings_without_asking_and_marks_dirty()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós lunaa", "en"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Equal("lunaa", Word(1, 1).Text);
        Assert.Equal(2500, Word(1, 1).StartMs);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.StatusLyricsUpdated, 0), Vm.StatusText);
        Assert.Equal("lunaa", Vm.Lyrics.Lines[1].Words[1].Text);
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 4, 4), Vm.SyncProgressText);
    }

    [Fact]
    public async Task The_editor_opens_with_the_current_lyrics()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(null);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([OriginalText], Dialogs.EditLyricsTexts);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_loss_asks_and_declining_reopens_the_editor_with_the_users_text()
    {
        await OpenAsync(synced: true);
        const string unrelated = "Otra cosa\nmuy distinta";
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(unrelated, "en"));
        Dialogs.LyricsResults.Enqueue(null);
        Dialogs.Confirmations.Enqueue(false);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([OriginalText, unrelated], Dialogs.EditLyricsTexts);
        Assert.Equal(string.Format(Strings.ConfirmLyricsLoseTimings, 4), Dialogs.ConfirmMessages.Single());
        Assert.Equal("Hola", Word(0, 0).Text);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Declining_the_loss_reopens_the_editor_with_the_language_the_user_chose()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Otra cosa\nmuy distinta", "fr"));
        Dialogs.LyricsResults.Enqueue(null);
        Dialogs.Confirmations.Enqueue(false);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal([Vm.Document.Project.Language, "fr"], Dialogs.EditLyricsLanguages);
        Assert.Equal("en", Dialogs.EditLyricsLanguages[0]);
        Assert.Equal("en", Vm.Document.Project.Language);
    }

    [Fact]
    public async Task A_loss_accepted_applies_the_new_text_and_clears_the_timings()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Otra cosa\nmuy distinta", "en"));
        Dialogs.Confirmations.Enqueue(true);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal(1, Dialogs.EditLyricsCalls);
        Assert.Equal("Otra", Word(0, 0).Text);
        Assert.All(Vm.Document.Project.Lines.SelectMany(line => line.Words), word => Assert.Null(word.StartMs));
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.StatusLyricsUpdated, 4), Vm.StatusText);
    }

    [Fact]
    public async Task Declining_then_accepting_a_second_edit_applies_the_second_text()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Otra cosa\nmuy distinta", "en"));
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós lunaa", "en"));
        Dialogs.Confirmations.Enqueue(false);

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal(2500, Word(1, 1).StartMs);
        Assert.Equal("lunaa", Word(1, 1).Text);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Unchanged_text_leaves_the_project_clean()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("  Hola   mundo \nadiós  luna ", "en"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(2500, Word(1, 1).StartMs);
        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task A_language_only_change_marks_dirty_and_keeps_the_timings()
    {
        await OpenAsync(synced: true);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós luna", "es"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.True(Vm.Document.IsDirty);
        Assert.Equal("es", Vm.Document.Project.Language);
        Assert.Equal(1000, Word(0, 0).StartMs);
        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task A_dropped_txt_on_a_synced_project_goes_through_the_same_flow()
    {
        await OpenAsync(synced: true);
        const string text = "Hola mundo\nadiós lunaa";
        var file = Fixture.CreateFile("letra.txt", text);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(text, "en"));

        await Vm.OpenFilesAsync([file]);

        Assert.Equal([text], Dialogs.EditLyricsTexts);
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Equal("lunaa", Word(1, 1).Text);
        Assert.Equal(2500, Word(1, 1).StartMs);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_dropped_txt_that_loses_timings_asks_first()
    {
        await OpenAsync(synced: true);
        const string text = "Otra cosa\nmuy distinta";
        var file = Fixture.CreateFile("letra.txt", text);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult(text, "en"));
        Dialogs.Confirmations.Enqueue(true);

        await Vm.OpenFilesAsync([file]);

        Assert.Equal(string.Format(Strings.ConfirmLyricsLoseTimings, 4), Dialogs.ConfirmMessages.Single());
        Assert.Equal("Otra", Word(0, 0).Text);
        Assert.Null(Word(0, 0).StartMs);
    }

    [Fact]
    public async Task Editing_lyrics_refreshes_the_hint_and_the_word_states()
    {
        await OpenAsync(synced: true);
        Assert.Equal(Strings.SyncHintAllSynced, Vm.SyncHint);
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós luna ya", "en"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.Equal(LyricWordState.Next, Vm.Lyrics.Lines[1].Words[2].State);
        Assert.Equal(string.Format(Strings.SyncProgressFormat, 4, 5), Vm.SyncProgressText);
        Assert.NotEqual(Strings.SyncHintAllSynced, Vm.SyncHint);
    }
}
