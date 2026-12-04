using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests;

public sealed class BackgroundExportTests : IDisposable
{
    private readonly string _folder;
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeAudioPlayer _player = new();
    private readonly FakeVideoExporter _exporter = new();
    private readonly FakeBackgroundSourceFactory _backgrounds = new();
    private readonly CountingSleepLog _sleepBlockers = new();
    private readonly MainViewModel _vm;

    public BackgroundExportTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);

        _vm = new MainViewModel(
            _dialogs, _player, Path.Combine(_folder, "settings.json"),
            _exporter,
            () => "C:\\fake\\ffmpeg.exe",
            (_, _) => Task.FromResult<string?>("libx264"),
            () =>
            {
                _sleepBlockers.Created++;
                return new CountingSleep(_sleepBlockers);
            },
            _ => { },
            backgroundSources: _backgrounds)
        {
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

    private string CreateFile(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    private async Task OpenAsync(Action<KaraokeStyle> style)
    {
        var project = ViewModelFixture.CreateProject(CreateFile("a.mp3"));
        style(project.Style);
        var path = Path.Combine(_folder, "demo.fursing");
        ProjectFile.Save(project, path);
        await _vm.OpenProjectAsync(path);
    }

    private async Task<ExportViewModel> PrepareAsync(Action<KaraokeStyle> style, bool confirm = false)
    {
        await OpenAsync(style);
        if (confirm)
            _dialogs.Confirmations.Enqueue(true);

        await _vm.ExportCommand.ExecuteAsync(null);
        var export = Assert.Single(_dialogs.ExportsShown);
        export.OutputPath = Path.Combine(_folder, "salida.mp4");
        export.SelectedResolution = new ResolutionOption(1280, 720);
        export.SelectedFps = 24;
        return export;
    }

    private Task<ExportViewModel> PrepareVideoAsync() =>
        PrepareAsync(style => (style.BackgroundMode, style.BackgroundVideo) = (BackgroundMode.Video, CreateFile("clip.mp4")));

    private BackgroundRequest ExportRequest() => Assert.Single(_backgrounds.Requests, r => r.ExportMode);

    private FakeBackgroundSource ExportSource() => Assert.Single(_backgrounds.Created, source => source.Request!.ExportMode);

    [Fact]
    public async Task The_source_is_created_when_the_export_starts_with_the_chosen_size_and_rate()
    {
        var export = await PrepareVideoAsync();
        Assert.DoesNotContain(_backgrounds.Requests, r => r.ExportMode);

        await export.StartCommand.ExecuteAsync(null);

        Assert.True(export.IsCompleted);
        var request = ExportRequest();
        Assert.Equal((BackgroundMode.Video, 1280, 720, 24, "C:\\fake\\ffmpeg.exe"),
            (request.Mode, request.Width, request.Height, request.FramesPerSecond, request.FfmpegPath));
        Assert.EndsWith("clip.mp4", request.Video);
    }

    [Fact]
    public async Task The_source_is_disposed_exactly_once_when_the_export_succeeds()
    {
        var export = await PrepareVideoAsync();

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(1, ExportSource().DisposeCount);
    }

    [Fact]
    public async Task The_source_is_disposed_when_the_export_fails()
    {
        var export = await PrepareVideoAsync();
        _exporter.Mode = FakeExportMode.Fail;

        await export.StartCommand.ExecuteAsync(null);

        Assert.True(export.IsFailed);
        Assert.Equal(1, ExportSource().DisposeCount);
    }

    [Fact]
    public async Task The_source_is_disposed_when_the_export_throws_something_unexpected()
    {
        var export = await PrepareVideoAsync();
        _exporter.Mode = FakeExportMode.Throw;

        await export.StartCommand.ExecuteAsync(null);

        Assert.True(export.IsFailed);
        Assert.Equal(1, ExportSource().DisposeCount);
    }

    [Fact]
    public async Task Cancelling_disposes_the_source_without_hanging()
    {
        var export = await PrepareVideoAsync();
        _exporter.Mode = FakeExportMode.WaitForCancellation;

        var running = export.StartCommand.ExecuteAsync(null);
        await _exporter.Started;
        Assert.Equal(0, ExportSource().DisposeCount);
        export.CancelCommand.Execute(null);
        await running.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(1, ExportSource().DisposeCount);
    }

    [Fact]
    public async Task A_background_with_missing_files_asks_first_and_stops_on_no()
    {
        await OpenAsync(style =>
        {
            style.BackgroundMode = BackgroundMode.Image;
            style.Background = Path.Combine(_folder, "perdido.png");
        });
        _dialogs.Confirmations.Enqueue(false);

        await _vm.ExportCommand.ExecuteAsync(null);

        Assert.Equal([string.Format(Strings.ExportBackgroundMissing, "perdido.png")], _dialogs.ConfirmMessages);
        Assert.Empty(_dialogs.ExportsShown);
    }

    [Fact]
    public async Task A_background_with_missing_files_continues_on_yes_with_the_default_background()
    {
        var export = await PrepareAsync(
            style =>
            {
                style.BackgroundMode = BackgroundMode.Slideshow;
                style.BackgroundImages = [Path.Combine(_folder, "uno.png"), Path.Combine(_folder, "dos.png")];
            },
            confirm: true);

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal([string.Format(Strings.ExportBackgroundMissing, "uno.png, dos.png")], _dialogs.ConfirmMessages);
        Assert.True(export.IsCompleted);
    }

    [Fact]
    public async Task A_background_that_is_there_asks_nothing()
    {
        await PrepareVideoAsync();

        Assert.Empty(_dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task The_default_background_creates_no_source()
    {
        var export = await PrepareAsync(_ => { });

        await export.StartCommand.ExecuteAsync(null);

        Assert.Equal(BackgroundMode.Default, ExportRequest().Mode);
        Assert.DoesNotContain(_backgrounds.Created, source => source.Request!.ExportMode);
    }

    [Fact]
    public async Task A_background_that_cannot_be_created_ends_the_export_as_failed_and_the_dialog_can_close()
    {
        var export = await PrepareVideoAsync();
        _backgrounds.ThrowOnExport = true;

        await export.StartCommand.ExecuteAsync(null);

        Assert.True(export.IsFailed);
        Assert.Equal(Strings.ExportFailed, export.ResultText);
        Assert.Equal("No se pudo crear el fondo.", export.Details);
        Assert.False(export.IsRunning);
        Assert.True(export.ConfirmClose());
        Assert.True(export.StartCommand.CanExecute(null));
        Assert.Equal(1, _sleepBlockers.Created);
        Assert.Equal(1, _sleepBlockers.Disposed);
    }

    private sealed class CountingSleep(CountingSleepLog log) : IDisposable
    {
        public void Dispose() => log.Disposed++;
    }

    private sealed class CountingSleepLog
    {
        public int Created { get; set; }

        public int Disposed { get; set; }
    }
}
