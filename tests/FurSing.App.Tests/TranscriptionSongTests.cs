using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.Tests;

public sealed class TranscriptionSongTests : TranscriptionTestBase
{
    [Fact]
    public async Task A_missing_runtime_names_it_and_nothing_else_happens()
    {
        await OpenSongAsync();
        Setup.IsRuntimeInstalled = false;
        Setup.EngineInstalled = false;

        await RunSong();

        var message = Assert.Single(Dialogs.Errors);
        Assert.Contains("Microsoft Visual C++ 2015–2022 (x64)", message);
        Assert.Contains("Comprobar requisitos", message);
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.Empty(Setup.Installed);
        Assert.Empty(Engine.Requests);
        Assert.False(T.IsWorking);
    }

    [Fact]
    public async Task Missing_downloads_are_listed_with_sizes_and_origin_and_refusing_does_nothing()
    {
        await OpenSongAsync();
        Setup.EngineInstalled = false;
        Setup.InstalledModels.Clear();
        T.Quality = TranscriptionQuality.Fast;
        Dialogs.Confirmations.Enqueue(false);

        await RunSong();

        var question = Assert.Single(Dialogs.ConfirmMessages);
        Assert.Contains("9 MB", question);
        Assert.Contains("«Rápida» (190 MB)", question);
        Assert.Contains("github.com", question);
        Assert.Contains("huggingface.co", question);
        Assert.Contains(Setup.Folder, question);
        Assert.Empty(Setup.Installed);
        Assert.Empty(Engine.Requests);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Only_the_missing_model_is_listed_when_the_engine_is_there()
    {
        await OpenSongAsync();
        Setup.InstalledModels.Remove(TranscriptionQuality.Faithful);
        T.Quality = TranscriptionQuality.Faithful;
        Dialogs.Confirmations.Enqueue(false);

        await RunSong();

        var question = Assert.Single(Dialogs.ConfirmMessages);
        Assert.Contains("1,08 GB", question);
        Assert.DoesNotContain("El programa de transcripción (", question);
        Assert.DoesNotContain("github.com", question);
    }

    [Fact]
    public async Task Accepting_downloads_with_progress_in_the_status_and_then_recognises()
    {
        await OpenSongAsync();
        Setup.InstalledModels.Remove(TranscriptionQuality.Fast);
        T.Quality = TranscriptionQuality.Fast;
        Dialogs.Confirmations.Enqueue(true);
        var seen = new List<(string Text, double Progress, bool Known, string Bar)>();
        Setup.OnInstall = (_, progress, _) =>
        {
            progress!.Report(new DownloadProgress(100_000_000, 190_085_487));
            seen.Add((T.StatusText, T.Progress, T.IsProgressKnown, T.StatusBarText));
            return Task.CompletedTask;
        };

        await RunSong();

        Assert.Equal(["model:Fast"], Setup.Installed);
        var (text, progressValue, known, bar) = Assert.Single(seen);
        Assert.Equal("Descargando el modelo… 52 % (100 de 190 MB)", text);
        Assert.InRange(progressValue, 0.52, 0.53);
        Assert.True(known);
        Assert.Equal("Descargando 52 %", bar);
        Assert.Single(Engine.Requests);
        Assert.Equal("", T.StatusBarText);
    }

    [Fact]
    public async Task A_cancelled_download_says_so_and_starts_no_recognition()
    {
        await OpenSongAsync();
        Setup.InstalledModels.Clear();
        Dialogs.Confirmations.Enqueue(true);
        var started = NewGate();
        Setup.OnInstall = async (_, _, token) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
        };

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        Assert.True(T.IsWorking);
        Assert.True(T.IsDownloading);
        T.CancelCommand.Execute(null);
        await run.WaitAsync(Limit);

        Assert.Equal(Strings.TranscribeStatusDownloadCancelled, T.StatusText);
        Assert.Empty(Engine.Requests);
        Assert.False(T.IsWorking);
        Assert.False(T.IsDownloading);
    }

    [Theory]
    [InlineData(DownloadFailure.Network, "conexión")]
    [InlineData(DownloadFailure.Http, "servidor")]
    [InlineData(DownloadFailure.WrongHash, "descartó")]
    [InlineData(DownloadFailure.Disk, "disco")]
    [InlineData(DownloadFailure.AlreadyDownloading, "ya se está descargando")]
    public async Task A_failed_download_reports_its_reason_and_starts_no_recognition(DownloadFailure reason, string expected)
    {
        await OpenSongAsync();
        Setup.InstalledModels.Clear();
        Dialogs.Confirmations.Enqueue(true);
        Setup.OnInstall = (_, _, _) => throw new DownloadException(reason, "x");

        await RunSong();

        Assert.Contains(expected, Assert.Single(Dialogs.Errors));
        Assert.Contains("se conserva", Dialogs.Errors[0]);
        Assert.Empty(Engine.Requests);
        Assert.False(T.IsWorking);
    }

    [Fact]
    public async Task A_result_is_applied_at_once_to_a_project_without_lyrics()
    {
        await OpenSongAsync();
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        Assert.False(Vm.Document.IsDirty);

        await RunSong();

        var request = Assert.Single(Engine.Requests);
        Assert.Equal("auto", request.Language);
        Assert.Equal("medium", request.DtwPreset);
        Assert.InRange(request.Threads, 1, 4);
        Assert.EndsWith("a.mp3", request.AudioPath);
        var line = Assert.Single(Vm.Document.Project.Lines);
        Assert.Equal(["Hello", "brave", "world"], line.Words.Select(word => word.Text));
        Assert.Equal(1000, line.Words[0].StartMs);
        Assert.True(Vm.HasLyrics);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(["en"], Vm.Document.Project.Languages);
        Assert.Equal(string.Format(Strings.TranscribeStatusReady, 1, 3), T.StatusText);
        Assert.Contains("borrador", T.StatusText);
        Assert.False(T.HasPendingResult);
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.False(T.IsWorking);
    }

    [Fact]
    public async Task The_chosen_language_is_what_the_program_receives()
    {
        await OpenSongAsync();
        T.Language = "es";

        await RunSong();

        Assert.Equal("es", Engine.Requests[0].Language);
    }

    [Fact]
    public async Task The_model_and_its_time_preset_are_what_the_setup_gives()
    {
        await OpenSongAsync();
        Setup.DtwPresetOf = _ => "tiny";

        await RunSong();

        Assert.Equal("tiny", Engine.Requests[0].DtwPreset);
        Assert.Equal(Setup.ModelPath(T.Quality), Engine.Requests[0].ModelPath);
    }

    [Fact]
    public void The_language_list_starts_with_auto_and_follows_the_catalog_in_spanish()
    {
        Assert.Equal("auto", T.Languages[0].Value);
        Assert.Equal("Detectar idioma", T.Languages[0].Label);
        Assert.Equal("es", T.Languages[1].Value);
        Assert.Equal("Español", T.Languages[1].Label);
        Assert.Equal(25, T.Languages.Count);
        Assert.Equal("auto", T.Language);
    }

    [Fact]
    public void The_levels_have_their_names()
    {
        Assert.Equal(["Rápida", "Media", "Fiel"], T.Qualities.Select(option => option.Label));
        Assert.Equal(TranscriptionQuality.Medium, T.Quality);
    }

    [Fact]
    public async Task No_recognised_words_show_a_message_and_leave_the_project_alone()
    {
        await OpenSongAsync();
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        Engine.DefaultResult = new TranscriptionResult("en", []);

        await RunSong();

        Assert.Contains("ninguna palabra", Assert.Single(Dialogs.Errors));
        Assert.False(Vm.Document.IsDirty);
        Assert.False(Vm.HasLyrics);
        Assert.False(T.HasPendingResult);
    }

    [Fact]
    public async Task A_result_for_a_project_with_lyrics_is_kept_pending_until_applied()
    {
        await OpenSongAsync(lyrics: true);

        await RunSong();

        Assert.True(T.HasPendingResult);
        Assert.Equal(string.Format(Strings.TranscribePendingSummary, 1, 3), T.PendingSummary);
        Assert.Equal("Hola", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.Empty(Dialogs.ConfirmMessages);

        Dialogs.Confirmations.Enqueue(true);
        T.ApplyPendingCommand.Execute(null);

        Assert.Equal([Strings.ConfirmImportSubtitles], Dialogs.ConfirmMessages);
        Assert.Equal("Hello", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.False(T.HasPendingResult);
        Assert.Equal(string.Format(Strings.TranscribeStatusReady, 1, 3), T.StatusText);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Applying_a_pending_result_over_synchronised_lyrics_warns_about_the_timings()
    {
        await OpenAsync(synced: true);

        await RunSong();
        Dialogs.Confirmations.Enqueue(false);
        T.ApplyPendingCommand.Execute(null);

        Assert.Equal([Strings.ConfirmImportSubtitlesTimings], Dialogs.ConfirmMessages);
        Assert.True(T.HasPendingResult);
        Assert.Equal("Hola", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_discarded_pending_result_changes_nothing()
    {
        await OpenSongAsync(lyrics: true);
        await RunSong();

        T.DiscardPendingCommand.Execute(null);

        Assert.False(T.HasPendingResult);
        Assert.Equal("", T.PendingSummary);
        Assert.Equal("Hola", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.False(T.ApplyPendingCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(TranscriptionFailure.AudioUnreadable, "No se pudo leer el audio «a.mp3»")]
    [InlineData(TranscriptionFailure.EngineFailed, "falló")]
    [InlineData(TranscriptionFailure.NoResult, "sin dar un resultado")]
    [InlineData(TranscriptionFailure.EngineMissing, "No se encontró el programa")]
    [InlineData(TranscriptionFailure.ModelMissing, "No se encontró el modelo")]
    [InlineData(TranscriptionFailure.RuntimeMissing, "Visual C++ 2015–2022 (x64)")]
    public async Task Each_failure_reason_has_its_own_message_and_no_result(TranscriptionFailure reason, string expected)
    {
        await OpenSongAsync();
        Engine.OnTranscribe = (_, _, _) => throw Failure(reason, "línea final del programa");

        await RunSong();

        Assert.Contains(expected, Assert.Single(Dialogs.Errors));
        Assert.False(Vm.HasLyrics);
        Assert.False(T.HasPendingResult);
        Assert.Equal("línea final del programa", T.ErrorDetails);
        Assert.False(T.IsWorking);
    }

    [Fact]
    public async Task Recognition_shows_stages_progress_and_the_elapsed_time()
    {
        await OpenSongAsync();
        var started = NewGate();
        var release = NewGate();
        var preparing = "";
        Engine.OnTranscribe = async (_, progress, token) =>
        {
            progress!.Report(new TranscriptionProgress(TranscriptionStage.PreparingAudio, 0));
            preparing = T.StatusText;
            Fixture.Clock = 83_000;
            progress.Report(new TranscriptionProgress(TranscriptionStage.Recognising, 0.4));
            started.SetResult();
            await release.Task.WaitAsync(token);
            return Engine.DefaultResult;
        };

        var run = StartSong();
        await started.Task.WaitAsync(Limit);

        Assert.Equal(Strings.TranscribeStatusPreparing, preparing);
        Assert.Equal("Reconociendo… 40 % · 1:23", T.StatusText);
        Assert.True(T.IsProgressKnown);
        Assert.Equal(0.4, T.Progress, 3);
        Assert.Equal("Transcribiendo…", T.StatusBarText);
        Assert.True(T.IsWorking);
        Fixture.Clock = 90_000;
        T.Tick();
        Assert.Equal("Reconociendo… 40 % · 1:30", T.StatusText);

        release.SetResult();
        await run.WaitAsync(Limit);
        Assert.False(T.IsWorking);
        Assert.False(T.IsProgressKnown);
    }

    [Fact]
    public async Task Cancelling_during_recognition_stops_it_and_leaves_the_project_alone()
    {
        await OpenSongAsync();
        var started = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, NewGate(), Engine.DefaultResult);

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        T.CancelCommand.Execute(null);
        await run.WaitAsync(Limit);

        Assert.Equal(Strings.TranscribeStatusCancelled, T.StatusText);
        Assert.False(Vm.HasLyrics);
        Assert.False(T.HasPendingResult);
        Assert.False(T.IsWorking);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Replacing_the_project_during_recognition_cancels_it_and_says_why()
    {
        await OpenSongAsync();
        var started = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, NewGate(), Engine.DefaultResult);

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        Vm.NewProject();
        await run.WaitAsync(Limit);

        Assert.Equal(Strings.TranscribeStatusSongChanged, T.StatusText);
        Assert.False(Vm.HasLyrics);
        Assert.False(T.HasPendingResult);
    }

    [Fact]
    public async Task Changing_the_audio_during_recognition_cancels_it()
    {
        await OpenSongAsync();
        var started = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, NewGate(), Engine.DefaultResult);

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("otra.mp3"));
        await Vm.ChooseAudioCommand.ExecuteAsync(null);
        await run.WaitAsync(Limit);

        Assert.Equal(Strings.TranscribeStatusSongChanged, T.StatusText);
        Assert.False(Vm.HasLyrics);
    }

    [Fact]
    public async Task Choosing_the_same_audio_again_does_not_cancel_the_job()
    {
        await OpenSongAsync();
        var started = NewGate();
        var release = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, release, Engine.DefaultResult);

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        Dialogs.AudioPicks.Enqueue(Vm.Document.Project.Audio!.Path);
        await Vm.ChooseAudioCommand.ExecuteAsync(null);
        release.SetResult();
        await run.WaitAsync(Limit);

        Assert.True(Vm.HasLyrics);
    }

    [Fact]
    public async Task A_pending_result_is_dropped_when_the_project_changes()
    {
        await OpenSongAsync(lyrics: true);
        await RunSong();
        Assert.True(T.HasPendingResult);

        Vm.NewProject();

        Assert.False(T.HasPendingResult);
        Assert.Equal(Strings.TranscribeStatusSongChanged, T.StatusText);
    }

    [Fact]
    public async Task Synchronising_disables_the_commands_but_a_running_job_goes_on()
    {
        await OpenSongAsync();
        var started = NewGate();
        var release = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, release, Engine.DefaultResult);
        Assert.True(T.TranscribeSongCommand.CanExecute(null));

        var run = StartSong();
        await started.Task.WaitAsync(Limit);
        Vm.IsSyncing = true;
        Assert.False(T.TranscribeSongCommand.CanExecute(null));
        Assert.False(T.TranscribeFolderCommand.CanExecute(null));
        Assert.True(T.IsWorking);
        Assert.True(T.CancelCommand.CanExecute(null));
        Vm.IsSyncing = false;
        release.SetResult();
        await run.WaitAsync(Limit);

        Assert.True(Vm.HasLyrics);
        Assert.True(T.TranscribeSongCommand.CanExecute(null));
    }

    [Fact]
    public void Without_audio_the_song_command_is_disabled()
    {
        Assert.False(T.TranscribeSongCommand.CanExecute(null));
        Assert.True(T.TranscribeFolderCommand.CanExecute(null));
    }

    [Fact]
    public async Task Leaving_with_a_job_running_asks_first_and_can_be_refused()
    {
        await OpenSongAsync();
        var started = NewGate();
        Engine.OnTranscribe = FakeTranscriptionEngine.Blocked(started, NewGate(), Engine.DefaultResult);
        var run = StartSong();
        await started.Task.WaitAsync(Limit);

        Dialogs.Confirmations.Enqueue(false);
        Assert.False(Vm.ConfirmClose());
        Assert.Equal([Strings.TranscribeLeaveConfirm], Dialogs.ConfirmMessages);
        Assert.True(T.IsWorking);

        Dialogs.Confirmations.Enqueue(true);
        Assert.True(Vm.ConfirmClose());
        await run.WaitAsync(Limit);
        Assert.False(T.IsWorking);
    }

    [Fact]
    public async Task Leaving_with_nothing_running_does_not_ask_about_transcription()
    {
        await OpenSongAsync();

        Assert.True(Vm.ConfirmClose());
        Assert.Empty(Dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task The_status_text_is_empty_when_idle()
    {
        await OpenSongAsync();

        Assert.Equal("", T.StatusText);
        Assert.Equal("", T.StatusBarText);
        Assert.False(T.IsWorking);
    }
}
