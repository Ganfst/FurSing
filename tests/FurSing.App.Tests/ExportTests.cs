using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Model;

namespace FurSing.App.Tests;

public sealed class ExportTests : IDisposable
{
    private readonly string _folder;
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeAudioPlayer _player = new();
    private readonly FakeVideoExporter _exporter = new();
    private readonly SleepCounter _sleep = new();
    private readonly FakeBackgroundSourceFactory _backgrounds = new();
    private readonly MainViewModel _vm;
    private string? _ffmpeg = "C:\\fake\\ffmpeg.exe";
    private string? _encoder = "libx264";

    public ExportTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);

        _vm = new MainViewModel(
            _dialogs, _player, Path.Combine(_folder, "settings.json"),
            _exporter,
            () => _ffmpeg,
            (_, _) => Task.FromResult<string?>(_encoder),
            _sleep.Create,
            _ => { },
            backgroundSources: _backgrounds)
        {
            DefaultProjectsFolder = Path.Combine(_folder, "Proyectos"),
            DefaultVideosFolder = Path.Combine(_folder, "Videos"),
        };
    }

    public void Dispose()
    {
        _vm.Dispose();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Una carpeta temporal que no se puede borrar no debe tumbar el test.
        }
    }

    private async Task OpenAsync(bool synced = true, Action<KaraokeProject>? tweak = null)
    {
        var audio = Path.Combine(_folder, "a.mp3");
        File.WriteAllText(audio, "x");
        var project = ViewModelFixture.CreateProject(audio, synced);
        tweak?.Invoke(project);
        var path = Path.Combine(_folder, "demo.fursing");
        FurSing.Core.Persistence.ProjectFile.Save(project, path);
        await _vm.OpenProjectAsync(path);
    }

    private async Task<ExportViewModel> PrepareAsync()
    {
        await OpenAsync();
        await _vm.ExportCommand.ExecuteAsync(null);
        return Assert.Single(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task Export_is_available_only_with_audio_and_a_synced_word()
    {
        Assert.False(_vm.ExportCommand.CanExecute(null));

        await OpenAsync(synced: false);
        Assert.False(_vm.ExportCommand.CanExecute(null));

        _vm.Document.Project.Lines[0].Words[0].StartMs = 1000;
        _vm.Document.Project.Lines[0].Words[0].EndMs = 1500;
        _vm.Lyrics.Rebuild(_vm.Document.Project.Lines);
        Assert.True(_vm.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Export_is_not_available_while_syncing()
    {
        await OpenAsync();
        Assert.True(_vm.ExportCommand.CanExecute(null));

        _vm.IsSyncing = true;

        Assert.False(_vm.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Missing_ffmpeg_shows_an_error_and_no_dialog()
    {
        await OpenAsync();
        _ffmpeg = null;

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal([Strings.ExportFfmpegMissing], _dialogs.Errors);
        Assert.Empty(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task Ffmpeg_without_a_usable_encoder_shows_the_same_error()
    {
        await OpenAsync();
        _encoder = null;

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal([Strings.ExportFfmpegMissing], _dialogs.Errors);
        Assert.Empty(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task Unsynced_words_ask_for_confirmation_and_stop_on_no()
    {
        await OpenAsync(tweak: p => { p.Lines[1].Words[1].StartMs = null; p.Lines[1].Words[1].EndMs = null; });
        _dialogs.Confirmations.Enqueue(false);

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal([string.Format(Strings.ExportUnsyncedWarning, 1)], _dialogs.ConfirmMessages);
        Assert.Empty(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task Unsynced_words_continue_on_yes()
    {
        await OpenAsync(tweak: p => { p.Lines[1].Words[1].StartMs = null; p.Lines[1].Words[1].EndMs = null; });
        _dialogs.Confirmations.Enqueue(true);

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task Playback_is_paused_and_exporting_is_true_while_the_dialog_is_open()
    {
        await OpenAsync();
        _vm.TogglePlaybackCommand.Execute(null);
        Assert.True(_vm.IsPlaying);
        var wasExporting = false;
        _dialogs.OnShowExport = _ => wasExporting = _vm.IsExporting;

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.True(wasExporting);
        Assert.False(_vm.IsExporting);
        Assert.False(_vm.IsPlaying);
    }

    [Fact]
    public async Task Default_output_is_artist_and_title_in_the_videos_folder()
    {
        var export = await PrepareAsync();

        Assert.Equal(Path.Combine(_folder, "Videos", "Artista - Canción.mp4"), export.OutputPath);
    }

    [Fact]
    public async Task Default_output_is_made_unique_instead_of_overwriting()
    {
        var videos = Path.Combine(_folder, "Videos");
        Directory.CreateDirectory(videos);
        File.WriteAllText(Path.Combine(videos, "Artista - Canción.mp4"), "x");
        File.WriteAllText(Path.Combine(videos, "Artista - Canción (2).mp4"), "x");

        var export = await PrepareAsync();

        Assert.Equal(Path.Combine(videos, "Artista - Canción (3).mp4"), export.OutputPath);
    }

    [Fact]
    public async Task Default_name_falls_back_to_the_title_then_the_project_file()
    {
        await OpenAsync(tweak: p => p.Metadata.Artist = "");
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.EndsWith("Canción.mp4", _dialogs.ExportsShown[0].OutputPath);

        await OpenAsync(tweak: p => { p.Metadata.Artist = ""; p.Metadata.Title = ""; });
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.EndsWith("demo.mp4", _dialogs.ExportsShown[1].OutputPath);
    }

    [Fact]
    public async Task Choosing_the_destination_uses_the_save_dialog()
    {
        var export = await PrepareAsync();
        var chosen = Path.Combine(_folder, "Otro", "mio.mp4");
        _dialogs.VideoPicks.Enqueue(chosen);

        export.ChooseOutputCommand.Execute(null);

        Assert.Equal(chosen, export.OutputPath);
        Assert.Equal(Path.Combine(_folder, "Videos"), _dialogs.VideoPickCalls[0].InitialDirectory);
        Assert.Equal("Artista - Canción.mp4", _dialogs.VideoPickCalls[0].SuggestedName);
    }

    [Fact]
    public async Task Cancelling_the_save_dialog_keeps_the_destination()
    {
        var export = await PrepareAsync();
        var before = export.OutputPath;
        _dialogs.VideoPicks.Enqueue(null);

        export.ChooseOutputCommand.Execute(null);

        Assert.Equal(before, export.OutputPath);
    }

    [Fact]
    public async Task The_request_is_built_from_the_options_and_the_project()
    {
        var export = await PrepareAsync();
        export.SelectedResolution = export.Resolutions[1];
        export.SelectedFps = 25;

        await export.StartCommand.ExecuteAsync(null);

        var request = Assert.IsType<FurSing.Media.Export.VideoExportRequest>(_exporter.Request);
        Assert.Equal("C:\\fake\\ffmpeg.exe", request.FfmpegPath);
        Assert.Equal(Path.Combine(_folder, "a.mp3"), request.AudioPath);
        Assert.Equal(export.OutputPath, request.OutputPath);
        Assert.Equal(1280, request.Width);
        Assert.Equal(720, request.Height);
        Assert.Equal(25, request.Fps);
        Assert.Equal(60000, request.DurationMs);
        Assert.Equal("Canción", request.Title);
        Assert.Equal("Artista", request.Artist);
        Assert.Equal("Álbum", request.Album);
        Assert.Equal("libx264", request.VideoEncoder);
        Assert.True(Directory.Exists(Path.Combine(_folder, "Videos")));
    }

    [Fact]
    public async Task The_frame_writer_fills_the_buffer_and_draws_the_lyrics()
    {
        var export = await PrepareAsync();
        export.SelectedResolution = export.Resolutions[1];
        export.SelectedFps = 30;
        _exporter.FrameIndexes = [0, 36];

        await export.StartCommand.ExecuteAsync(null);

        var before = _exporter.Frames[0];
        var sung = _exporter.Frames[1];
        Assert.Equal(1280 * 720 * 4, before.Length);
        Assert.Contains(before, b => b != 0);
        Assert.False(before.AsSpan().SequenceEqual(sung));
    }

    [Fact]
    public async Task The_title_card_reaches_the_exported_frames()
    {
        // Con la letra desplazada a los 10 s la tarjeta (4 s) cabe antes de la primera frase.
        await OpenAsync(tweak: project =>
        {
            foreach (var word in project.Lines.SelectMany(line => line.Words))
            {
                word.StartMs += 9000;
                word.EndMs += 9000;
            }
        });
        await _vm.ExportCommand.ExecuteAsync(null);
        var export = Assert.Single(_dialogs.ExportsShown);
        export.SelectedResolution = export.Resolutions[1];
        export.SelectedFps = 30;
        _exporter.FrameIndexes = [0, 60, 150];

        await export.StartCommand.ExecuteAsync(null);

        // La tarjeta ya se ve entera en 0 ms y a los 2 s, y a los 5 s terminó: sin ella los tres cuadros serían iguales.
        Assert.True(_exporter.Frames[0].AsSpan().SequenceEqual(_exporter.Frames[1]));
        Assert.False(_exporter.Frames[0].AsSpan().SequenceEqual(_exporter.Frames[2]));
    }

    [Fact]
    public async Task A_successful_export_completes_with_full_progress()
    {
        var export = await PrepareAsync();

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(ExportState.Completed, export.State);
        Assert.Equal(1, export.Progress);
        Assert.Equal(string.Format(Strings.ExportCompleted, "Artista - Canción.mp4"), export.ResultText);
        Assert.Equal(string.Format(Strings.ExportProgressFormat, 100), export.ProgressText);
        Assert.Equal(export.OutputPath, export.ExportedPath);
        Assert.True(export.OpenFolderCommand.CanExecute(null));
        Assert.Equal(1, _sleep.Created);
        Assert.Equal(1, _sleep.Disposed);
    }

    [Fact]
    public async Task A_failed_export_shows_the_details()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.Fail;

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(ExportState.Failed, export.State);
        Assert.Equal(Strings.ExportFailed, export.ResultText);
        Assert.Equal("Detalle técnico de ffmpeg", export.Details);
        Assert.True(export.HasDetails);
        Assert.False(export.OpenFolderCommand.CanExecute(null));
        Assert.Equal(1, _sleep.Disposed);
    }

    [Fact]
    public async Task Cancelling_returns_to_ready_and_locks_options_while_running()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;

        var run = export.StartCommand.ExecuteAsync(null);
        await _exporter.Started;

        Assert.Equal(ExportState.Running, export.State);
        Assert.False(export.IsIdle);
        Assert.False(export.ChooseOutputCommand.CanExecute(null));
        Assert.False(export.StartCommand.CanExecute(null));
        Assert.True(export.CancelCommand.CanExecute(null));

        export.CancelCommand.Execute(null);
        await run;

        Assert.Equal(ExportState.Ready, export.State);
        Assert.Equal(Strings.ExportCancelled, export.ResultText);
        Assert.True(export.IsIdle);
        Assert.Equal(1, _sleep.Disposed);
    }

    [Fact]
    public async Task Closing_while_running_asks_and_cancels_on_yes()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;
        var run = export.StartCommand.ExecuteAsync(null);
        await _exporter.Started;

        _dialogs.Confirmations.Enqueue(false);
        Assert.False(export.ConfirmClose());
        Assert.Equal(ExportState.Running, export.State);

        _dialogs.Confirmations.Enqueue(true);
        Assert.False(export.ConfirmClose());
        await run;

        Assert.Equal([Strings.ExportConfirmCancel, Strings.ExportConfirmCancel], _dialogs.ConfirmMessages);
        Assert.Equal(ExportState.Ready, export.State);
        Assert.True(export.ConfirmClose());
    }

    [Fact]
    public async Task The_taskbar_state_follows_the_export()
    {
        await OpenAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;
        Task? run = null;
        var seen = new List<(bool Running, double Progress, System.Windows.Shell.TaskbarItemProgressState Taskbar)>();
        _dialogs.OnShowExport = export =>
        {
            run = export.StartCommand.ExecuteAsync(null);
            seen.Add((_vm.IsExportRunning, _vm.ExportProgress, _vm.ExportTaskbarState));
            export.Progress = 0.4;
            seen.Add((_vm.IsExportRunning, _vm.ExportProgress, _vm.ExportTaskbarState));
            export.CancelCommand.Execute(null);
        };

        await _vm.ExportCommand.ExecuteAsync(null);
        await run!;

        Assert.True(seen[0].Running);
        Assert.NotEqual(System.Windows.Shell.TaskbarItemProgressState.None, seen[0].Taskbar);
        Assert.Equal(0.4, seen[1].Progress);
        Assert.False(_vm.IsExportRunning);
        Assert.Equal(0, _vm.ExportProgress);
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.None, _vm.ExportTaskbarState);
    }

    [Fact]
    public async Task An_unexpected_exception_ends_in_failed_without_escaping_the_command()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.Throw;

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(ExportState.Failed, export.State);
        Assert.Equal(Strings.ExportFailed, export.ResultText);
        Assert.Equal("Fallo inesperado al dibujar", export.Details);
        Assert.Equal(1, _sleep.Disposed);
    }

    [Fact]
    public async Task An_unusable_destination_reports_the_destination_text_and_never_calls_the_exporter()
    {
        var export = await PrepareAsync();
        export.OutputPath = Path.Combine(_folder, "a.mp3", "sub", "video.mp4");

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(ExportState.Failed, export.State);
        Assert.Equal(Strings.ExportDestinationFailed, export.ResultText);
        Assert.NotEqual(Strings.ExportFailed, export.ResultText);
        Assert.Null(_exporter.Request);
    }

    [Theory]
    [InlineData("a.mp3")]
    [InlineData("A.MP3")]
    public async Task A_destination_equal_to_the_audio_is_refused(string name)
    {
        var export = await PrepareAsync();
        export.OutputPath = Path.Combine(_folder, name);

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(ExportState.Failed, export.State);
        Assert.Equal(Strings.ExportSameAsAudio, export.ResultText);
        Assert.Null(_exporter.Request);
        Assert.Equal("x", File.ReadAllText(Path.Combine(_folder, "a.mp3")));
    }

    [Theory]
    [InlineData("mivideo", "mivideo.mp4")]
    [InlineData("clip.avi", "clip.avi.mp4")]
    [InlineData("ok.MP4", "ok.MP4")]
    public async Task A_destination_without_the_mp4_extension_gets_it_appended(string typed, string expected)
    {
        var export = await PrepareAsync();
        export.OutputPath = Path.Combine(_folder, typed);

        await export.StartCommand.ExecuteAsync(null);

        var full = Path.Combine(_folder, expected);
        Assert.Equal(full, export.OutputPath);
        Assert.Equal(full, _exporter.Request!.OutputPath);
    }

    [Fact]
    public async Task A_failed_export_leaves_nothing_at_the_destination_and_a_successful_one_does()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.Fail;
        await export.StartCommand.ExecuteAsync(null);
        Assert.False(File.Exists(export.OutputPath));

        _exporter.Mode = FakeExportMode.Succeed;
        await export.StartCommand.ExecuteAsync(null);
        Assert.True(File.Exists(export.OutputPath));
    }

    [Fact]
    public async Task Closing_returns_true_when_the_export_ended_while_the_question_was_open()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;
        var run = export.StartCommand.ExecuteAsync(null);
        await _exporter.Started;
        _dialogs.Confirmations.Enqueue(true);
        _dialogs.OnConfirm = () => export.State = ExportState.Completed;

        Assert.True(export.ConfirmClose());

        _dialogs.OnConfirm = null;
        export.CancelCommand.Execute(null);
        await run;
    }

    [Fact]
    public async Task Progress_is_clamped_and_late_callbacks_do_not_overwrite_a_cancelled_export()
    {
        var export = await PrepareAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;
        _exporter.ProgressValues = [0.25, 0.75, 7];
        var run = export.StartCommand.ExecuteAsync(null);
        await _exporter.Started;

        for (var i = 0; i < 100 && export.Progress < 1; i++)
            await Task.Delay(20);
        Assert.Equal(1, export.Progress);

        export.CancelCommand.Execute(null);
        await run;
        Assert.Equal(0, export.Progress);

        _exporter.ProgressSink!.Report(0.9);
        await Task.Delay(200);

        Assert.Equal(0, export.Progress);
        Assert.Equal(ExportState.Ready, export.State);
    }

    [Fact]
    public async Task Chosen_settings_are_written_to_the_project_and_dirty_it_only_when_they_change()
    {
        var export = await PrepareAsync();
        Assert.False(_vm.Document.IsDirty);

        await export.StartCommand.ExecuteAsync(null);
        Assert.False(_vm.Document.IsDirty);

        export.SelectedResolution = export.Resolutions[1];
        export.SelectedFps = 60;
        await export.StartCommand.ExecuteAsync(null);

        var settings = _vm.Document.Project.Export;
        Assert.Equal((1280, 720, 60), (settings.Width, settings.Height, settings.Fps));
        Assert.True(_vm.Document.IsDirty);
    }

    [Fact]
    public async Task The_export_uses_its_own_copy_of_the_project()
    {
        var export = await PrepareAsync();
        export.SelectedResolution = export.Resolutions[1];
        _exporter.FrameIndexes = [0, 36];

        // Se borran todos los tiempos del proyecto después de abrir el diálogo.
        foreach (var word in _vm.Document.Project.Lines.SelectMany(line => line.Words))
        {
            word.StartMs = null;
            word.EndMs = null;
        }

        await export.StartCommand.ExecuteAsync(null);

        Assert.False(_exporter.Frames[0].AsSpan().SequenceEqual(_exporter.Frames[1]));
    }

    [Fact]
    public async Task HasExported_is_false_at_the_start_and_true_after_a_successful_export()
    {
        Assert.False(_vm.HasExported);
        await OpenAsync();
        _dialogs.OnShowExport = export => export.StartCommand.ExecuteAsync(null).GetAwaiter().GetResult();

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.True(_vm.HasExported);
        Assert.Equal(GuideState.Exported, _vm.GuideState);
        Assert.Equal(Strings.GuideHintExported, _vm.GuideHint);
        Assert.Equal(PrimaryAction.None, _vm.PrimaryAction);
        Assert.All(_vm.GuideSteps, step => Assert.Equal(GuideStepState.Done, step.State));
    }

    [Fact]
    public async Task HasExported_stays_false_when_the_export_fails_or_the_dialog_is_closed()
    {
        await OpenAsync();
        _exporter.Mode = FakeExportMode.Fail;
        _dialogs.OnShowExport = export => export.StartCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.False(_vm.HasExported);

        _dialogs.OnShowExport = null;
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.False(_vm.HasExported);
        Assert.Equal(GuideState.Review, _vm.GuideState);
    }

    [Fact]
    public async Task HasExported_goes_back_to_false_after_New_and_after_Open()
    {
        await OpenAsync();
        _dialogs.OnShowExport = export => export.StartCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.True(_vm.HasExported);

        _dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);
        _vm.NewProject();
        Assert.False(_vm.HasExported);

        await OpenAsync();
        await _vm.ExportCommand.ExecuteAsync(null);
        Assert.True(_vm.HasExported);

        _dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);
        await OpenAsync();
        Assert.False(_vm.HasExported);
        Assert.Equal(GuideState.Review, _vm.GuideState);
    }

    private sealed class SleepCounter
    {
        public int Created { get; private set; }

        public int Disposed { get; private set; }

        public IDisposable Create()
        {
            Created++;
            return new Token(this);
        }

        private sealed class Token(SleepCounter owner) : IDisposable
        {
            public void Dispose() => owner.Disposed++;
        }
    }
}
