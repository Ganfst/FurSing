using System.Diagnostics;
using FurSing.App.Preview;
using FurSing.Media.Background;
using FurSing.Media.Export;
using SkiaSharp;

namespace FurSing.App.Tests;

/// <summary>
/// Lo que hace <see cref="KaraokePreview"/> en pausa (fuente observada y reintentos) con el fondo de video de verdad:
/// tras un salto debe terminar mostrando el fotograma de la posición nueva. Se omite si no hay ffmpeg.
/// </summary>
public sealed class PausedVideoPreviewTests : IDisposable
{
    private const int Width = 64, Height = 48, Fps = 10, Frames = 8;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));
    private readonly string? _ffmpeg = FfmpegLocator.Find(AppContext.BaseDirectory, Environment.GetEnvironmentVariable("PATH"));

    public PausedVideoPreviewTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Una carpeta temporal que no se puede borrar no debe tumbar el test.
        }
    }

    private static int RedOf(int index) => 20 + index * 30;

    private string GenerateVideo()
    {
        var path = Path.Combine(_folder, "clip.mkv");
        var info = new ProcessStartInfo(_ffmpeg!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
                 {
                     "-y", "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pixel_format", "bgra",
                     "-video_size", $"{Width}x{Height}", "-framerate", Fps.ToString(), "-i", "pipe:0",
                     "-c:v", "ffv1", "-pix_fmt", "bgra", path,
                 })
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info)!;
        var errors = process.StandardError.ReadToEndAsync();
        var frame = new byte[Width * Height * 4];
        for (var i = 0; i < Frames; i++)
        {
            for (var k = 0; k < frame.Length; k += 4)
            {
                frame[k] = 100;
                frame[k + 1] = 60;
                frame[k + 2] = (byte)RedOf(i);
                frame[k + 3] = 255;
            }

            process.StandardInput.BaseStream.Write(frame);
        }

        process.StandardInput.Close();
        process.WaitForExit();
        errors.Wait();
        return path;
    }

    private static int Paint(ObservedBackgroundSource source, int timeMs)
    {
        using var bitmap = new SKBitmap(Width, Height);
        bitmap.Erase(SKColors.Black);
        using var canvas = new SKCanvas(bitmap);
        source.ForgetLastDraw();
        source.Draw(canvas, Width, Height, timeMs);
        return bitmap.GetPixel(Width / 2, Height / 2).Red;
    }

    [Fact]
    public void After_a_seek_while_paused_the_retries_end_on_the_frame_of_the_new_position()
    {
        if (_ffmpeg is null)
            return;

        using var inner = new VideoBackgroundSource(_ffmpeg, GenerateVideo(), Width, Height, Fps);
        var observed = new ObservedBackgroundSource(inner);
        var retry = new BackgroundRetry();
        var clock = Stopwatch.StartNew();

        // Lo que haría la vista previa: pintar y, mientras la fuente no esté al día, volver a pintar.
        int PaintUntilCurrent(int timeMs)
        {
            int red;
            do
            {
                red = Paint(observed, timeMs);
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "El fotograma no llegó.");
                if (retry.ShouldRetry(observed.HadNothing))
                    Thread.Sleep(BackgroundRetry.IntervalMs);
                else
                    break;
            }
            while (true);

            return red;
        }

        Assert.InRange(PaintUntilCurrent(150), RedOf(1) - 3, RedOf(1) + 3);

        // El salto pinta una vez; si la fuente aún enseña el fotograma viejo tiene que pedir otro pintado.
        var first = Paint(observed, 60650);
        if (Math.Abs(first - RedOf(6)) > 3)
        {
            Assert.True(observed.HadNothing, "Enseña el fotograma viejo y no pide volver a pintar.");
            Assert.True(retry.ShouldRetry(observed.HadNothing));
        }

        retry.Reset();
        Assert.InRange(PaintUntilCurrent(60650), RedOf(6) - 3, RedOf(6) + 3);
        Assert.False(observed.HadNothing);
        Assert.False(retry.ShouldRetry(observed.HadNothing));
    }
}
