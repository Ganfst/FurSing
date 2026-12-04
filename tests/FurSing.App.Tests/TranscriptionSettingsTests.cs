using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Settings;
using FurSing.Core.Transcription;

namespace FurSing.App.Tests;

public sealed class TranscriptionSettingsTests : TranscriptionTestBase
{
    private TranscriptionSettingsViewModel Section()
    {
        Vm.OpenSettingsCommand.Execute(null);
        return Dialogs.SettingsShown[^1].Transcription;
    }

    [Fact]
    public void The_chosen_level_is_remembered_in_the_settings_file()
    {
        T.Quality = TranscriptionQuality.Faithful;

        Assert.Equal("faithful", AppSettingsStore.Load(Fixture.SettingsPath).TranscriptionQuality);

        using var second = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), Fixture.SettingsPath);
        Assert.Equal(TranscriptionQuality.Faithful, second.Transcription.Quality);
    }

    [Fact]
    public void An_unknown_stored_level_means_medium()
    {
        File.WriteAllText(Fixture.SettingsPath, """{"TranscriptionQuality":"enorme"}""");

        using var other = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), Fixture.SettingsPath);

        Assert.Equal(TranscriptionQuality.Medium, other.Transcription.Quality);
    }

    [Fact]
    public void A_level_changed_by_another_window_is_adopted_without_being_written_back()
    {
        using var other = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), Fixture.SettingsPath);
        other.Transcription.Quality = TranscriptionQuality.Fast;

        Vm.ChangeTheme("dark");

        Assert.Equal(TranscriptionQuality.Fast, T.Quality);
        Assert.Equal("fast", AppSettingsStore.Load(Fixture.SettingsPath).TranscriptionQuality);
    }

    [Fact]
    public void The_language_is_not_remembered()
    {
        T.Language = "fr";

        using var second = new MainViewModel(new FakeDialogService(), new FakeAudioPlayer(), Fixture.SettingsPath);

        Assert.Equal("auto", second.Transcription.Language);
    }

    [Fact]
    public void The_section_lists_the_three_levels_with_size_and_state()
    {
        Setup.InstalledModels.Remove(TranscriptionQuality.Faithful);

        var section = Section();

        Assert.Equal(["Rápida", "Media", "Fiel"], section.Models.Select(model => model.Name));
        Assert.Equal(["190 MB", "539 MB", "1,08 GB"], section.Models.Select(model => model.SizeText));
        Assert.Equal(["Descargado", "Descargado", "Sin descargar"], section.Models.Select(model => model.StateText));
        Assert.False(section.Models[2].DeleteCommand.CanExecute(null));
        Assert.True(section.Models[0].DeleteCommand.CanExecute(null));
        Assert.Equal(Setup.Folder, section.Folder);
    }

    [Fact]
    public void Deleting_asks_first_and_refusing_keeps_the_model()
    {
        var section = Section();
        Dialogs.Confirmations.Enqueue(false);

        section.Models[1].DeleteCommand.Execute(null);

        Assert.Contains("«Media» (539 MB)", Assert.Single(Dialogs.ConfirmMessages));
        Assert.Empty(Setup.Deleted);
        Assert.True(section.Models[1].IsInstalled);
    }

    [Fact]
    public void Confirming_deletes_the_model_and_updates_its_state()
    {
        var section = Section();
        Dialogs.Confirmations.Enqueue(true);

        section.Models[1].DeleteCommand.Execute(null);

        Assert.Equal([TranscriptionQuality.Medium], Setup.Deleted);
        Assert.False(section.Models[1].IsInstalled);
        Assert.Equal(Strings.TranscribeModelMissing, section.Models[1].StateText);
        Assert.False(section.Models[1].DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void A_model_that_cannot_be_deleted_says_so()
    {
        var section = Section();
        Setup.DeleteSucceeds = false;
        Dialogs.Confirmations.Enqueue(true);

        section.Models[0].DeleteCommand.Execute(null);

        Assert.Contains("No se pudo borrar", Assert.Single(Dialogs.Errors));
        Assert.True(section.Models[0].IsInstalled);
    }

    [Fact]
    public async Task A_model_in_use_cannot_be_deleted()
    {
        await OpenSongAsync();
        var section = Section();
        var started = NewGate();
        var release = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, release, Engine.DefaultResult);

        var run = StartSong();
        await started.Task.WaitAsync(Limit);

        Assert.True(section.Models[1].IsInUse);
        Assert.False(section.Models[1].DeleteCommand.CanExecute(null));
        Assert.True(section.Models[0].DeleteCommand.CanExecute(null));

        // Aunque el comando se fuerce, el viewmodel se niega.
        Assert.False(T.TryDeleteModel(TranscriptionQuality.Medium));
        Assert.Contains("está en uso", Assert.Single(Dialogs.Errors));
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Empty(Setup.Deleted);

        release.SetResult();
        await run.WaitAsync(Limit);
        Assert.False(section.Models[1].IsInUse);
        Assert.True(section.Models[1].DeleteCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_model_with_songs_still_queued_is_in_use()
    {
        var section = Section();
        var (started, release) = BlockFirstRequest();
        PickFolder(SongsFolder("lote", "a.mp3", "b.mp3"));
        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        Assert.True(section.Models[1].IsInUse);
        Assert.False(section.Models[0].IsInUse);

        release.SetResult();
        await T.BatchTask!.WaitAsync(Limit);
        Assert.False(section.Models[1].IsInUse);
    }

    [Fact]
    public void The_runtime_state_and_hint_follow_the_installation()
    {
        var section = Section();
        Assert.Equal("Instalado", section.RuntimeStateText);
        Assert.Equal("", section.RuntimeHint);

        Setup.IsRuntimeInstalled = false;
        section.Refresh();

        Assert.Equal("No encontrado", section.RuntimeStateText);
        Assert.Contains("Comprobar requisitos", section.RuntimeHint);
        Assert.Contains("Visual C++ 2015–2022 (x64)", section.RuntimeHint);
    }

    [Fact]
    public void Reopening_Ajustes_reads_the_installation_again()
    {
        var section = Section();
        Setup.IsRuntimeInstalled = false;
        Setup.InstalledModels.Clear();

        Vm.OpenSettingsCommand.Execute(null);

        Assert.Equal("No encontrado", section.RuntimeStateText);
        Assert.All(section.Models, model => Assert.False(model.IsInstalled));
    }

    [Fact]
    public void Open_folder_opens_the_transcription_folder()
    {
        var section = Section();

        section.OpenFolderCommand.Execute(null);

        Assert.Equal([Setup.Folder], Fixture.OpenedFolders);
        Assert.True(Directory.Exists(Setup.Folder));
    }

    [Fact]
    public void Sizes_use_megabytes_under_a_thousand_and_gigabytes_with_two_decimals_above()
    {
        Assert.Equal("9 MB", TranscriptionViewModel.FormatSize(9_168_428));
        Assert.Equal("999 MB", TranscriptionViewModel.FormatSize(999_400_000));
        Assert.Equal("1,00 GB", TranscriptionViewModel.FormatSize(1_000_000_000));
        Assert.Equal("1,08 GB", TranscriptionViewModel.FormatSize(1_080_732_091));
    }

    [Fact]
    public void The_placeholder_level_texts_now_say_the_real_names()
    {
        Assert.Equal("Rápida", Strings.TranscribeFast);
        Assert.Equal("Media", Strings.TranscribeBalanced);
        Assert.Equal("Fiel", Strings.TranscribePrecise);
    }
}
