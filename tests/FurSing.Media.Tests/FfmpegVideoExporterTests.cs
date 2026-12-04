using System.Diagnostics;
using FurSing.Media.Export;

namespace FurSing.Media.Tests;

public sealed class FfmpegVideoExporterTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fursing-exp-" + Guid.NewGuid().ToString("N"));

    public FfmpegVideoExporterTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
            // Mejor esfuerzo.
        }
    }

    private string WriteSilentWav(int seconds)
    {
        var path = Path.Combine(_dir, "silencio.wav");
        const int rate = 8000;
        var dataLength = rate * 2 * seconds;
        using var stream = File.Create(path);
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataLength);
        w.Write("WAVEfmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8.ToArray());
        w.Write(dataLength);
        w.Write(new byte[dataLength]);
        return path;
    }

    private VideoExportRequest Request(string audio, string output, int durationMs = 1000, int fps = 10) =>
        new(FfmpegFactAttribute.FfmpegPath!, audio, output, 160, 90, fps, durationMs, "Título", "Artista", "", "libx264");

    private static void Solid(int index, Span<byte> destination)
    {
        var shade = (byte)(index * 20);
        for (var i = 0; i < destination.Length; i += 4)
        {
            destination[i] = shade;
            destination[i + 1] = 80;
            destination[i + 2] = (byte)(255 - shade);
            destination[i + 3] = 255;
        }
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public async Task Export_ProducesH264AndAacFile()
    {
        var audio = WriteSilentWav(1);
        var output = Path.Combine(_dir, "salida.mp4");
        var reports = new List<double>();
        var frames = new List<int>();

        await new FfmpegVideoExporter().ExportAsync(Request(audio, output),
            (i, d) =>
            {
                Assert.Equal(160 * 90 * 4, d.Length);
                frames.Add(i);
                Solid(i, d);
            },
            new SyncProgress(reports.Add), CancellationToken.None);

        Assert.True(File.Exists(output));
        Assert.True(new FileInfo(output).Length > 0);
        Assert.Equal(Enumerable.Range(0, 10), frames);
        Assert.Equal(1.0, reports[^1]);
        Assert.Equal(reports.OrderBy(x => x), reports);

        var probe = FfmpegFactAttribute.FfprobePath!;
        Assert.False(File.Exists(Path.Combine(_dir, "salida.parcial.mp4")));

        var info = new ProcessStartInfo(probe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var a in new[] { "-v", "error", "-show_entries", "stream=codec_type,codec_name,width,height", "-of", "csv=p=0", output })
            info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var text = await p.StandardOutput.ReadToEndAsync();
        await p.WaitForExitAsync();

        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();
        Assert.Contains("h264,video,160,90", lines);
        Assert.Contains(lines, l => l.StartsWith("aac,audio", StringComparison.Ordinal));
        Assert.Equal(2, lines.Count);
    }

    [FfmpegFact]
    public async Task Cancel_InTheMiddle_DeletesFileAndThrows()
    {
        var audio = WriteSilentWav(60);
        var output = Path.Combine(_dir, "cancelado.mp4");
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new FfmpegVideoExporter().ExportAsync(Request(audio, output, 60_000, 30),
                (i, d) =>
                {
                    Solid(i, d);
                    if (i == 20)
                        cts.Cancel();
                },
                null, cts.Token));

        Assert.False(File.Exists(output));
    }

    [FfmpegFact]
    public async Task Failure_LeavesExistingFileIntact()
    {
        var output = Path.Combine(_dir, "previo.mp4");
        File.WriteAllText(output, "viejo");

        await Assert.ThrowsAsync<VideoExportException>(() =>
            new FfmpegVideoExporter().ExportAsync(Request(Path.Combine(_dir, "no-existe.wav"), output),
                Solid, null, CancellationToken.None));

        Assert.Equal("viejo", File.ReadAllText(output));
        Assert.False(File.Exists(Path.Combine(_dir, "previo.parcial.mp4")));
    }

    [FfmpegFact]
    public async Task Cancel_LeavesExistingFileIntact()
    {
        var audio = WriteSilentWav(60);
        var output = Path.Combine(_dir, "previo2.mp4");
        File.WriteAllText(output, "viejo");
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new FfmpegVideoExporter().ExportAsync(Request(audio, output, 60_000, 30),
                (i, d) =>
                {
                    Solid(i, d);
                    if (i == 5)
                        cts.Cancel();
                },
                null, cts.Token));

        Assert.Equal("viejo", File.ReadAllText(output));
        Assert.False(File.Exists(Path.Combine(_dir, "previo2.parcial.mp4")));
    }

    [FfmpegFact]
    public async Task Success_ReplacesExistingFile()
    {
        var audio = WriteSilentWav(1);
        var output = Path.Combine(_dir, "reemplazo.mp4");
        File.WriteAllText(output, "viejo");

        await new FfmpegVideoExporter().ExportAsync(Request(audio, output), Solid, null, CancellationToken.None);

        Assert.True(new FileInfo(output).Length > 5);
        Assert.False(File.Exists(Path.Combine(_dir, "reemplazo.parcial.mp4")));
    }

    [Fact]
    public async Task OutputSameAsAudio_ThrowsBeforeStartingAnyProcess()
    {
        var audio = Path.Combine(_dir, "a.mp3");
        File.WriteAllText(audio, "audio");
        var request = new VideoExportRequest(Path.Combine(_dir, "no-ffmpeg.exe"), audio, audio.ToUpperInvariant(),
            160, 90, 10, 1000, "", "", "", "libx264");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new FfmpegVideoExporter().ExportAsync(request, Solid, null, CancellationToken.None));
        Assert.Equal("audio", File.ReadAllText(audio));
    }

    [FfmpegFact]
    public async Task MissingAudio_ThrowsWithDetailsAndNoFile()
    {
        var output = Path.Combine(_dir, "sinaudio.mp4");

        var ex = await Assert.ThrowsAsync<VideoExportException>(() =>
            new FfmpegVideoExporter().ExportAsync(Request(Path.Combine(_dir, "no-existe.wav"), output),
                Solid, null, CancellationToken.None));

        Assert.False(string.IsNullOrWhiteSpace(ex.Details));
        Assert.False(File.Exists(output));
    }

    [FfmpegFact]
    public async Task WriterThatThrows_PropagatesAndLeavesNothingBehind()
    {
        var audio = WriteSilentWav(1);
        var output = Path.Combine(_dir, "falla.mp4");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new FfmpegVideoExporter().ExportAsync(Request(audio, output),
                (i, d) =>
                {
                    Solid(i, d);
                    if (i == 3)
                        throw new InvalidOperationException("boom");
                },
                null, CancellationToken.None));

        Assert.Equal("boom", ex.Message);
        Assert.False(File.Exists(output));
        Assert.False(File.Exists(Path.Combine(_dir, "falla.parcial.mp4")));
    }

    [Fact]
    public async Task MissingFfmpeg_ThrowsVideoExportException()
    {
        var request = new VideoExportRequest(Path.Combine(_dir, "no-ffmpeg.exe"), "a.wav", Path.Combine(_dir, "x.mp4"),
            160, 90, 10, 1000, "", "", "", "libx264");

        await Assert.ThrowsAsync<VideoExportException>(() =>
            new FfmpegVideoExporter().ExportAsync(request, Solid, null, CancellationToken.None));
    }

    [Fact]
    public async Task InvalidRequest_ThrowsArgumentException()
    {
        var request = new VideoExportRequest("ffmpeg.exe", "a.wav", "x.mp4", 161, 90, 10, 1000, "", "", "", "libx264");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new FfmpegVideoExporter().ExportAsync(request, Solid, null, CancellationToken.None));
    }

    [Fact]
    public void SleepBlocker_CanBeCreatedAndDisposedTwice()
    {
        var blocker = new SleepBlocker();
        blocker.Dispose();
        blocker.Dispose();
    }

    /// <summary>IProgress síncrono: Progress&lt;T&gt; publica en otro hilo y el test no podría comprobar el final.</summary>
    private sealed class SyncProgress(Action<double> onReport) : IProgress<double>
    {
        public void Report(double value) => onReport(value);
    }
}
