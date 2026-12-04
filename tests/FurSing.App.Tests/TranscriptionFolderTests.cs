using FurSing.App.Resources;
using FurSing.App.ViewModels;
using FurSing.Core.Persistence;
using FurSing.Core.Transcription;

namespace FurSing.App.Tests;

public sealed class TranscriptionFolderTests : TranscriptionTestBase
{
    private static string States(TranscriptionViewModel t) =>
        string.Join(",", t.BatchItems.Select(item => item.State.ToString()[0]));

    [Fact]
    public async Task A_missing_runtime_stops_before_the_folder_is_even_asked_for()
    {
        Setup.IsRuntimeInstalled = false;

        await RunFolder();

        Assert.Contains("Visual C++", Assert.Single(Dialogs.Errors));
        Assert.Empty(Dialogs.FolderPickCalls);
    }

    [Fact]
    public async Task Cancelling_the_folder_dialog_does_nothing()
    {
        Dialogs.FolderPicks.Enqueue(null);

        await RunFolder();

        Assert.Single(Dialogs.FolderPickCalls);
        Assert.False(T.HasBatch);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task A_folder_without_audio_says_so()
    {
        Dialogs.FolderPicks.Enqueue(SongsFolder("vacia", "notas.txt"));

        await RunFolder();

        Assert.Equal([Strings.TranscribeFolderEmpty], Dialogs.Errors);
        Assert.False(T.HasBatch);
    }

    [Fact]
    public async Task When_every_song_already_has_a_project_the_message_gives_the_counts()
    {
        Dialogs.FolderPicks.Enqueue(SongsFolder("hecha", "a.mp3", "a.fursing", "b.wav", "b.fursing"));

        await RunFolder();

        Assert.Equal(string.Format(Strings.TranscribeFolderNothing, 2, 2), Assert.Single(Dialogs.Errors));
        Assert.Empty(Dialogs.ConfirmMessages);
        Assert.False(T.HasBatch);
    }

    [Fact]
    public async Task The_question_gives_the_counts_the_level_and_where_the_projects_go()
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3", "c.mp3", "c.fursing");
        T.Quality = TranscriptionQuality.Faithful;
        Dialogs.FolderPicks.Enqueue(folder);
        Dialogs.Confirmations.Enqueue(false);

        await RunFolder();

        var question = Assert.Single(Dialogs.ConfirmMessages);
        Assert.Contains("2 canciones", question);
        Assert.Contains("«Fiel»", question);
        Assert.Contains("Se omiten 1", question);
        Assert.Contains("segundo plano", question);
        Assert.Contains("nombre.fursing", question);
        Assert.DoesNotContain("descargar", question);
        Assert.False(T.HasBatch);
        Assert.Empty(Engine.Requests);
    }

    [Fact]
    public async Task The_question_adds_the_downloads_when_something_is_missing()
    {
        Setup.EngineInstalled = false;
        Setup.InstalledModels.Clear();
        Dialogs.FolderPicks.Enqueue(SongsFolder("lote", "a.mp3"));
        Dialogs.Confirmations.Enqueue(false);

        await RunFolder();

        var question = Assert.Single(Dialogs.ConfirmMessages);
        Assert.Contains("1 canción", question);
        Assert.Contains("9 MB", question);
        Assert.Contains("539 MB", question);
        Assert.Contains("huggingface.co", question);
        Assert.Empty(Setup.Installed);
    }

    [Fact]
    public async Task Accepting_downloads_what_is_missing_once_and_then_runs_the_queue()
    {
        Setup.InstalledModels.Clear();
        PickFolder(SongsFolder("lote", "a.mp3"));

        await RunFolder();

        Assert.Equal(["model:Medium"], Setup.Installed);
        Assert.Single(Engine.Requests);
        Assert.Equal(1, T.BatchItems.Count(item => item.State == TranscriptionItemState.Done));
    }

    [Fact]
    public async Task A_failed_download_queues_nothing()
    {
        Setup.InstalledModels.Clear();
        Setup.OnInstall = (_, _, _) => throw new Media.Transcription.DownloadException(Media.Transcription.DownloadFailure.Network, "x");
        PickFolder(SongsFolder("lote", "a.mp3"));

        await RunFolder();

        Assert.Single(Dialogs.Errors);
        Assert.False(T.HasBatch);
        Assert.Empty(Engine.Requests);
    }

    [Fact]
    public async Task Each_song_gets_its_project_beside_it_that_opens_again_with_lyrics_times_and_language()
    {
        var folder = SongsFolder("lote", "b.mp3", "a.mp3");
        Fixture.Durations["a.mp3"] = 90_000;
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("D,D", States(T));
        Assert.Equal(["a.mp3", "b.mp3"], T.BatchItems.Select(item => item.Name));
        Assert.Equal(string.Format(Strings.TranscribeBatchDone, 2, 0, 0), T.BatchSummary);
        Assert.False(T.IsBatchRunning);
        Assert.True(T.HasBatch);
        Assert.Equal("", T.StatusBarText);

        var project = ProjectFile.Load(Path.Combine(folder, "a.fursing"));
        Assert.Equal("a", project.Metadata.Title);
        Assert.Equal(90_000, project.Audio!.DurationMs);
        Assert.Equal(Path.Combine(folder, "a.mp3"), project.Audio.Path, ignoreCase: true);
        Assert.Equal(["en"], project.Languages);
        var words = project.Lines.SelectMany(line => line.Words).ToList();
        Assert.Equal(["Hello", "brave", "world"], words.Select(word => word.Text));
        Assert.Equal(1000, words[0].StartMs);
        Assert.Equal(2600, words[2].EndMs);
        Assert.True(File.Exists(Path.Combine(folder, "b.fursing")));
    }

    [Fact]
    public async Task The_open_project_is_not_touched_by_the_folder_mode()
    {
        await OpenSongAsync(lyrics: true);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        PickFolder(SongsFolder("lote", "a.mp3"));

        await RunFolder();

        Assert.Equal("Hola", Vm.Document.Project.Lines[0].Words[0].Text);
        Assert.False(Vm.Document.IsDirty);
        Assert.False(T.HasPendingResult);
    }

    [Fact]
    public async Task A_song_that_already_has_a_project_is_skipped_and_never_overwritten()
    {
        var folder = SongsFolder("lote", "a.mp3", "a.fursing", "b.mp3");
        File.WriteAllText(Path.Combine(folder, "a.fursing"), "no es mío");
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("S,D", States(T));
        Assert.Equal("no es mío", File.ReadAllText(Path.Combine(folder, "a.fursing")));
        Assert.Single(Engine.Requests);
        Assert.Equal(string.Format(Strings.TranscribeBatchDone, 1, 1, 0), T.BatchSummary);
    }

    [Fact]
    public async Task A_project_that_appears_while_recognising_is_not_overwritten()
    {
        var folder = SongsFolder("lote", "a.mp3");
        var project = Path.Combine(folder, "a.fursing");
        Engine.OnTranscribe = (_, _, _) =>
        {
            File.WriteAllText(project, "llegó antes");
            return Task.FromResult(Engine.DefaultResult);
        };
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("S", States(T));
        Assert.Equal("llegó antes", File.ReadAllText(project));
    }

    [Fact]
    public async Task A_song_without_words_still_gets_a_project_with_the_audio_and_no_lyrics()
    {
        var folder = SongsFolder("lote", "a.mp3");
        Engine.DefaultResult = new TranscriptionResult("", []);
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("D", States(T));
        Assert.Equal(Strings.TranscribeItemDoneNoWords, T.BatchItems[0].StateText);
        var project = ProjectFile.Load(Path.Combine(folder, "a.fursing"));
        Assert.Empty(project.Lines);
        Assert.NotNull(project.Audio);
    }

    [Fact]
    public async Task A_failing_song_in_the_middle_is_marked_and_the_queue_goes_on()
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3", "c.mp3");
        Engine.OnTranscribe = (request, _, _) => request.AudioPath.EndsWith("b.mp3", StringComparison.Ordinal)
            ? throw Failure(TranscriptionFailure.EngineFailed)
            : Task.FromResult(Engine.DefaultResult);
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("D,F,D", States(T));
        Assert.StartsWith("Error:", T.BatchItems[1].StateText);
        Assert.False(File.Exists(Path.Combine(folder, "b.fursing")));
        Assert.Equal(string.Format(Strings.TranscribeBatchDone, 2, 0, 1), T.BatchSummary);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task An_unreadable_audio_fails_that_song_only()
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3");
        Fixture.Durations["a.mp3"] = null;
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("F,D", States(T));
        Assert.Single(Engine.Requests);
    }

    [Theory]
    [InlineData(TranscriptionFailure.EngineMissing)]
    [InlineData(TranscriptionFailure.ModelMissing)]
    [InlineData(TranscriptionFailure.RuntimeMissing)]
    public async Task A_failure_that_would_repeat_stops_the_queue_with_one_message(TranscriptionFailure reason)
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3", "c.mp3");
        Engine.OnTranscribe = (request, _, _) => request.AudioPath.EndsWith("b.mp3", StringComparison.Ordinal)
            ? throw Failure(reason)
            : Task.FromResult(Engine.DefaultResult);
        PickFolder(folder);

        await RunFolder();

        Assert.Equal("D,F,C", States(T));
        Assert.Equal(2, Engine.Requests.Count);
        Assert.Contains("Se detuvo", Assert.Single(Dialogs.Errors));
        Assert.False(T.IsBatchRunning);
    }

    [Fact]
    public async Task Cancelling_the_folder_stops_the_current_song_and_marks_the_rest()
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3", "c.mp3");
        var (started, _) = BlockFirstRequest();
        PickFolder(folder);

        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);
        Assert.True(T.IsBatchRunning);
        Assert.Equal("Working,Pending,Pending", string.Join(",", T.BatchItems.Select(item => item.State)));
        Assert.True(T.BatchItems[0].IsWorking);
        Assert.Equal(string.Format(Strings.TranscribeBatchProgressStart, 1, 3, "a.mp3"), T.BatchSummary);
        Assert.Equal("Transcribiendo 1 de 3", T.StatusBarText);
        Assert.False(T.IsWorking);

        T.CancelBatchCommand.Execute(null);
        await T.BatchTask!.WaitAsync(Limit);

        Assert.Equal("C,C,C", States(T));
        Assert.False(T.IsBatchRunning);
        Assert.Equal(string.Format(Strings.TranscribeBatchCancelled, 0, 0, 0), T.BatchSummary);
        Assert.False(File.Exists(Path.Combine(folder, "a.fursing")));
        Assert.Single(Engine.Requests);
    }

    [Fact]
    public async Task The_summary_shows_the_song_in_progress_with_its_percentage()
    {
        var folder = SongsFolder("lote", "a.mp3", "b.mp3");
        var started = NewGate();
        var release = NewGate();
        Engine.OnTranscribe = async (_, progress, token) =>
        {
            progress!.Report(new TranscriptionProgress(TranscriptionStage.Recognising, 0.4));
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return Engine.DefaultResult;
        };
        PickFolder(folder);

        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        Assert.Equal(string.Format(Strings.TranscribeBatchProgress, 1, 2, "a.mp3", 40), T.BatchSummary);
        Assert.Equal("Transcribiendo… 40 %", T.BatchItems[0].StateText);

        release.SetResult();
        await T.BatchTask!.WaitAsync(Limit);
        Assert.Equal(string.Format(Strings.TranscribeBatchDone, 2, 0, 0), T.BatchSummary);
    }

    [Fact]
    public async Task A_second_folder_is_added_to_the_end_of_the_queue()
    {
        var first = SongsFolder("uno", "a.mp3", "b.mp3");
        var second = SongsFolder("dos", "c.mp3");
        var (started, release) = BlockFirstRequest();
        PickFolder(first);
        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        PickFolder(second);
        await StartFolder().WaitAsync(Limit);
        Assert.Equal(3, T.BatchItems.Count);
        release.SetResult();
        await T.BatchTask!.WaitAsync(Limit);

        Assert.Equal("D,D,D", States(T));
        Assert.Equal(["a.mp3", "b.mp3", "c.mp3"], Engine.Requests.Select(request => Path.GetFileName(request.AudioPath)));
        Assert.True(File.Exists(Path.Combine(second, "c.fursing")));
        Assert.Equal(string.Format(Strings.TranscribeBatchDone, 3, 0, 0), T.BatchSummary);
    }

    [Fact]
    public async Task This_song_asked_while_a_folder_runs_goes_next_in_line()
    {
        await OpenSongAsync();
        var folder = SongsFolder("lote", "a.mp3", "b.mp3");
        var (started, release) = BlockFirstRequest();
        PickFolder(folder);
        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        var song = StartSong();
        Assert.True(T.IsWorking);
        Assert.Equal(Strings.TranscribeStatusWaiting, T.StatusText);
        release.SetResult();
        await song.WaitAsync(Limit);
        await T.BatchTask!.WaitAsync(Limit);

        var order = Engine.Requests.Select(request => Path.GetFileName(request.AudioPath)).ToList();
        Assert.Equal(["a.mp3", "a.mp3", "b.mp3"], order);
        Assert.Equal(Path.Combine(Fixture.Folder, "a.mp3"), Engine.Requests[1].AudioPath, ignoreCase: true);
        Assert.True(Vm.HasLyrics);
        Assert.Equal("D,D", States(T));
    }

    [Fact]
    public async Task Open_folder_opens_the_folder_of_the_queue()
    {
        var folder = SongsFolder("lote", "a.mp3");
        Assert.False(T.OpenBatchFolderCommand.CanExecute(null));
        PickFolder(folder);
        await RunFolder();

        T.OpenBatchFolderCommand.Execute(null);

        Assert.Equal([folder], Fixture.OpenedFolders);
    }

    [Fact]
    public async Task Leaving_with_a_folder_running_asks_first()
    {
        var (started, _) = BlockFirstRequest();
        PickFolder(SongsFolder("lote", "a.mp3", "b.mp3"));
        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        Dialogs.Confirmations.Enqueue(false);
        Assert.False(Vm.ConfirmClose());
        Assert.True(T.IsBatchRunning);

        Dialogs.Confirmations.Enqueue(true);
        Assert.True(Vm.ConfirmClose());
        await T.BatchTask!.WaitAsync(Limit);
        Assert.Equal("C,C", States(T));
        Assert.False(T.IsBatchRunning);
    }

    [Fact]
    public async Task Synchronising_disables_the_folder_command_but_not_a_running_queue()
    {
        var (started, release) = BlockFirstRequest();
        PickFolder(SongsFolder("lote", "a.mp3"));
        await StartFolder().WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);

        Vm.IsSyncing = true;
        Assert.False(T.TranscribeFolderCommand.CanExecute(null));
        Assert.True(T.IsBatchRunning);
        Assert.True(T.CancelBatchCommand.CanExecute(null));
        Vm.IsSyncing = false;
        release.SetResult();
        await T.BatchTask!.WaitAsync(Limit);

        Assert.Equal("D", States(T));
    }
}
