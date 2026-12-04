using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.Tests;

/// <summary>La palabra que la línea de tiempo tiene seleccionada y su efecto propio.</summary>
public sealed class SelectedWordTests : ViewModelTestBase
{
    [Fact]
    public void Nothing_is_selected_at_first()
    {
        Assert.False(Vm.HasSelectedWord);
        Assert.Equal("", Vm.SelectedWordText);
        Assert.Null(Vm.SelectedWordEffect);
    }

    [Fact]
    public void The_options_are_the_project_default_followed_by_the_five_effects()
    {
        Assert.Equal(6, Vm.SelectedWordEffects.Count);
        Assert.Null(Vm.SelectedWordEffects[0].Value);
        Assert.Equal(Strings.WordEffectSameAsProject, Vm.SelectedWordEffects[0].Label);
        Assert.Equal(Enum.GetValues<WordEffect>().Cast<WordEffect?>(), Vm.SelectedWordEffects.Skip(1).Select(option => option.Value));
    }

    [Fact]
    public async Task Selecting_a_word_shows_its_text_and_the_project_default_option()
    {
        await OpenAsync(synced: true);
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.SelectWord(new WordRef(0, 1));

        Assert.True(Vm.HasSelectedWord);
        Assert.Equal("mundo", Vm.SelectedWordText);
        Assert.Same(Vm.SelectedWordEffects[0], Vm.SelectedWordEffect);
        Assert.Contains(nameof(MainViewModel.HasSelectedWord), raised);
        Assert.Contains(nameof(MainViewModel.SelectedWordText), raised);
        Assert.Contains(nameof(MainViewModel.SelectedWordEffect), raised);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_word_with_its_own_effect_shows_that_option()
    {
        await OpenAsync(project => project.Lines[1].Words[0].Effect = WordEffect.Fade, synced: true);

        Vm.SelectWord(new WordRef(1, 0));

        Assert.Equal(WordEffect.Fade, Vm.SelectedWordEffect!.Value);
    }

    [Fact]
    public async Task Choosing_an_effect_sets_it_marks_the_project_and_refreshes_the_preview()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));
        var version = Vm.StyleVersion;

        Vm.SelectedWordEffect = Vm.SelectedWordEffects.Single(option => option.Value == WordEffect.Pop);

        Assert.Equal(WordEffect.Pop, Word(0, 1).Effect);
        Assert.Null(Word(0, 0).Effect);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(version + 1, Vm.StyleVersion);
        Assert.Equal(WordEffect.Pop, Vm.SelectedWordEffect!.Value);
    }

    [Fact]
    public async Task Choosing_the_project_default_clears_the_effect()
    {
        await OpenAsync(project => project.Lines[0].Words[1].Effect = WordEffect.Instant, synced: true);
        Vm.SelectWord(new WordRef(0, 1));

        Vm.SelectedWordEffect = Vm.SelectedWordEffects[0];

        Assert.Null(Word(0, 1).Effect);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Choosing_what_it_already_has_changes_nothing()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));
        var version = Vm.StyleVersion;

        Vm.SelectedWordEffect = Vm.SelectedWordEffects[0];

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(version, Vm.StyleVersion);
    }

    [Fact]
    public async Task Without_a_selected_word_choosing_an_effect_does_nothing()
    {
        await OpenAsync(synced: true);

        Vm.SelectedWordEffect = Vm.SelectedWordEffects[3];

        Assert.All(Vm.Document.Project.Lines.SelectMany(line => line.Words), word => Assert.Null(word.Effect));
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_word_that_does_not_exist_is_the_same_as_no_selection()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));

        Vm.SelectWord(new WordRef(9, 0));

        Assert.False(Vm.HasSelectedWord);
        Assert.Equal("", Vm.SelectedWordText);
    }

    [Fact]
    public async Task Releasing_the_selection_clears_it()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 0));

        Vm.SelectWord(null);

        Assert.False(Vm.HasSelectedWord);
        Assert.Null(Vm.SelectedWordEffect);
    }

    [Fact]
    public async Task Changing_the_lyrics_clears_the_selection()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós sol", "en"));

        Vm.EditLyricsCommand.Execute(null);

        Assert.False(Vm.HasSelectedWord);
    }

    [Fact]
    public async Task Opening_another_project_clears_the_selection()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));

        await OpenAsync();

        Assert.False(Vm.HasSelectedWord);
    }

    [Fact]
    public async Task Creating_a_project_clears_the_selection()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(0, 1));

        Vm.NewProject();

        Assert.False(Vm.HasSelectedWord);
    }

    [Fact]
    public async Task The_effect_survives_saving_and_reopening()
    {
        await OpenAsync(synced: true);
        Vm.SelectWord(new WordRef(1, 1));
        Vm.SelectedWordEffect = Vm.SelectedWordEffects.Single(option => option.Value == WordEffect.Underline);
        var path = Path.Combine(Fixture.Folder, "efecto.fursing");
        Dialogs.ProjectSavePicks.Enqueue(path);
        Assert.True(Vm.TrySave());

        await Vm.OpenProjectAsync(path);

        Assert.Equal(WordEffect.Underline, Word(1, 1).Effect);
    }
}
