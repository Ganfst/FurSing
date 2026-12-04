using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

/// <summary>Correcciones de la ventana principal que solo dependen del viewmodel.</summary>
public sealed class WindowFixesTests : ViewModelTestBase
{
    [Fact]
    public void No_module_can_be_selected_while_the_welcome_is_visible()
    {
        Assert.True(Vm.IsWelcomeVisible);

        Assert.All(Vm.Modules, item => Assert.False(Vm.SelectModuleCommand.CanExecute(item.Module)));
        Vm.SelectedModule = AppModule.Export;

        Assert.Equal(AppModule.Song, Vm.SelectedModule);
    }

    [Fact]
    public void Leaving_the_welcome_enables_the_modules_and_shows_the_module_of_the_current_step()
    {
        Vm.DismissWelcomeCommand.Execute(null);

        Assert.True(Vm.SelectModuleCommand.CanExecute(AppModule.Style));
        Assert.Equal(MainViewModel.ModuleOf(Vm.GuideStep), Vm.SelectedModule);
        Assert.True(Vm.Modules.Single(item => item.Module == Vm.SelectedModule).IsSelected);
    }

    [Fact]
    public async Task Leaving_the_welcome_by_loading_audio_shows_the_module_of_the_step()
    {
        await OpenAsync();

        Assert.False(Vm.IsWelcomeVisible);
        Assert.Equal(MainViewModel.ModuleOf(Vm.GuideStep), Vm.SelectedModule);
    }

    [Fact]
    public void The_guide_sentences_do_not_repeat_the_step_number_of_the_caption()
    {
        string[] sentences = [Strings.GuideHintNeedAudio, Strings.GuideHintNeedLyrics, Strings.GuideHintReadyToSync, Strings.GuideHintReview];

        Assert.All(sentences, sentence => Assert.DoesNotContain(" de 5", sentence));
        Assert.All(sentences, sentence => Assert.False(sentence.StartsWith("Paso", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_lyrics_empty_state_points_to_Editar_letra_in_the_module()
    {
        Assert.Contains("«Editar letra»", Strings.LyricsEmptyDrop);
        Assert.DoesNotContain("botón de arriba", Strings.LyricsEmptyDrop);
    }

    [Fact]
    public async Task A_song_without_title_shows_the_untitled_placeholder()
    {
        Assert.Equal(Strings.UntitledProject, Vm.TitleDisplay);

        await OpenAsync(project => project.Metadata.Title = "Canción");
        Assert.Equal("Canción", Vm.TitleDisplay);

        Vm.Title = "   ";
        Assert.Equal(Strings.UntitledProject, Vm.TitleDisplay);
    }

    [Fact]
    public void The_title_display_is_notified_when_the_title_changes()
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.Title = "Algo";

        Assert.Contains(nameof(MainViewModel.TitleDisplay), raised);
    }

    [Fact]
    public async Task Changing_the_effect_of_the_selected_word_during_a_pass_does_nothing()
    {
        await OpenAsync();
        Vm.SelectWord(new FurSing.Core.Timing.WordRef(0, 0));
        var before = Vm.SelectedWordEffect;
        Vm.StartSyncCommand.Execute(null);
        Assert.True(Vm.IsSyncing);

        Vm.SelectedWordEffect = Vm.SelectedWordEffects[2];

        Assert.Same(before, Vm.SelectedWordEffect);
        Assert.Null(Word(0, 0).Effect);
    }
}
