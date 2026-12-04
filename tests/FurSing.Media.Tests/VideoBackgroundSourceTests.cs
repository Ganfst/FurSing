using System.Diagnostics;
using System.Text;
using FurSing.Media.Background;
using SkiaSharp;

namespace FurSing.Media.Tests;

/// <summary>Un video de ocho fotogramas de colores distintos, hecho con el propio FFmpeg.</summary>
public sealed class TinyVideoFixture : IDisposable
{
    public const int Width = 64;
    public const int Height = 48;
    public const int Fps = 10;
    public const int FrameCount = 8;

    public TinyVideoFixture()
    {
        Directory = Path.Combine(Path.GetTempPath(), "fursing-video-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(Directory);
        VideoPath = Path.Combine(Directory, "colores.mkv");
        NotAVideoPath = Path.Combine(Directory, "texto.mkv");
        Fast30Path = Path.Combine(Directory, "rapido.mkv");
        File.WriteAllText(NotAVideoPath, "esto no es un video");

        if (FfmpegFactAttribute.FfmpegPath is { } ffmpeg)
        {
            Generate(ffmpeg, VideoPath, Fps, FrameCount);
            Generate(ffmpeg, Fast30Path, 30, 30);
        }
    }

    public string Directory { get; }

    public string VideoPath { get; }

    public string NotAVideoPath { get; }

    /// <summary>Video de 30 fotogramas a 30 fps, para comprobar la cadencia del exportador.</summary>
    public string Fast30Path { get; }

    /// <summary>Rojo del fotograma <paramref name="index"/>; verde y azul son fijos.</summary>
    public static int RedOf(int index) => 20 + (index % FrameCount) * 30;

    private static void Generate(string ffmpeg, string videoPath, int fps, int frameCount)
    {
        var startInfo = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
                 {
                     "-y", "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pixel_format", "bgra",
                     "-video_size", $"{Width}x{Height}", "-framerate", fps.ToString(), "-i", "pipe:0",
                     "-c:v", "ffv1", "-pix_fmt", "bgra", videoPath,
                 })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var errors = process.StandardError.ReadToEndAsync();
        var frame = new byte[Width * Height * 4];
        for (var i = 0; i < frameCount; i++)
        {
            for (var p = 0; p < frame.Length; p += 4)
            {
                frame[p] = 100;
                frame[p + 1] = 60;
                frame[p + 2] = (byte)RedOf(i);
                frame[p + 3] = 255;
            }

            process.StandardInput.BaseStream.Write(frame);
        }

        process.StandardInput.Close();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("No se pudo generar el video de prueba: " + errors.GetAwaiter().GetResult());
    }

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, true);
        }
        catch (IOException)
        {
            // Mejor esfuerzo.
        }
    }
}

public sealed class VideoBackgroundSourceTests(TinyVideoFixture fixture) : IClassFixture<TinyVideoFixture>
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private VideoBackgroundSource Open(bool exportMode = false, string? path = null) =>
        new(FfmpegFactAttribute.FfmpegPath!, path ?? fixture.VideoPath, TinyVideoFixture.Width, TinyVideoFixture.Height, TinyVideoFixture.Fps, exportMode);

    private static bool TryDraw(VideoBackgroundSource source, int timeMs, out int red)
    {
        using var bitmap = new SKBitmap(TinyVideoFixture.Width, TinyVideoFixture.Height);
        bitmap.Erase(SKColors.Black);
        using var canvas = new SKCanvas(bitmap);
        var drawn = source.Draw(canvas, TinyVideoFixture.Width, TinyVideoFixture.Height, timeMs);
        red = bitmap.GetPixel(TinyVideoFixture.Width / 2, TinyVideoFixture.Height / 2).Red;
        return drawn;
    }

    // En la vista previa el fotograma puede tardar en llegar: se vuelve a pedir el mismo instante, sin depender de plazos cortos.
    private static int Frame(VideoBackgroundSource source, int timeMs)
    {
        var clock = Stopwatch.StartNew();
        while (!TryDraw(source, timeMs, out _))
        {
            Assert.True(clock.Elapsed < Patience, $"El fotograma de {timeMs} ms no llegó.");
            Thread.Sleep(5);
        }

        TryDraw(source, timeMs, out var final);
        return final;
    }

    // Tras un salto la vista previa sigue mostrando el fotograma anterior hasta que llega el nuevo: se espera al de este color.
    private static void AssertFrameAfterJump(VideoBackgroundSource source, int timeMs, int expectedIndex)
    {
        var clock = Stopwatch.StartNew();
        int red;
        while (!TryDraw(source, timeMs, out red) || Math.Abs(red - TinyVideoFixture.RedOf(expectedIndex)) > 3)
        {
            Assert.True(clock.Elapsed < Patience, $"El fotograma {expectedIndex} de {timeMs} ms no llegó.");
            Thread.Sleep(5);
        }

        AssertFrame(expectedIndex, red);
    }

    private static void AssertFrame(int expectedIndex, int actualRed) =>
        Assert.InRange(actualRed, TinyVideoFixture.RedOf(expectedIndex) - 3, TinyVideoFixture.RedOf(expectedIndex) + 3);

    [FfmpegFact(NeedsFfprobe = true)]
    public void Sequential_frames_arrive_in_order_and_the_video_loops()
    {
        using var source = Open();

        for (var t = 50; t < 2500; t += 100)
            AssertFrame(t / 100, Frame(source, t));
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void Asking_twice_for_the_same_time_gives_the_same_frame()
    {
        using var source = Open();

        var first = Frame(source, 320);
        TryDraw(source, 330, out var again);

        AssertFrame(3, first);
        AssertFrame(3, again);
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void A_first_request_beyond_the_length_starts_at_the_time_modulo_the_duration_and_keeps_looping()
    {
        using var source = Open();

        // 2350 ms = dos vueltas y 750 ms: fotograma 7; después vuelve al 0.
        AssertFrame(7, Frame(source, 2350));
        AssertFrame(0, Frame(source, 2450));
        AssertFrame(1, Frame(source, 2550));
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void A_jump_backwards_gives_the_right_frame()
    {
        using var source = Open();

        AssertFrame(5, Frame(source, 550));
        AssertFrameAfterJump(source, 250, 2);
        AssertFrame(3, Frame(source, 350));
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void A_jump_far_ahead_restarts_at_that_position()
    {
        using var source = Open();

        AssertFrame(1, Frame(source, 150));
        AssertFrameAfterJump(source, 60650, 6); // 60 650 ms mod 800 = 650
        AssertFrame(7, Frame(source, 60750));
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void The_source_says_when_it_shows_the_frame_of_an_old_position()
    {
        using var source = Open();
        AssertFrame(1, Frame(source, 150));
        Assert.False(source.ShowsStaleFrame);

        // Mientras se ve el fotograma 1 en lugar del 6 la fuente lo avisa; con el 6 en pantalla ya no.
        var clock = Stopwatch.StartNew();
        while (true)
        {
            Assert.True(TryDraw(source, 60650, out var red));
            if (Math.Abs(red - TinyVideoFixture.RedOf(6)) <= 3)
                break;

            AssertFrame(1, red);
            Assert.True(source.ShowsStaleFrame, "Dibujó el fotograma viejo sin avisar de que lo era.");
            Assert.True(clock.Elapsed < Patience, "El fotograma nuevo no llegó.");
            Thread.Sleep(2);
        }

        Assert.False(source.ShowsStaleFrame);
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void In_preview_mode_the_last_frame_stays_until_the_new_one_arrives()
    {
        using var source = Open();
        AssertFrame(1, Frame(source, 150));

        // El salto reinicia el proceso: hasta que llegue su primer fotograma se sigue viendo el anterior.
        var clock = Stopwatch.StartNew();
        while (true)
        {
            Assert.True(TryDraw(source, 60650, out var red), "Se dibujó el degradado entre dos fotogramas.");
            if (Math.Abs(red - TinyVideoFixture.RedOf(6)) <= 3)
                break;

            AssertFrame(1, red);
            Assert.True(clock.Elapsed < Patience, "El fotograma nuevo no llegó.");
            Thread.Sleep(2);
        }
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void Export_mode_returns_the_exact_frame_at_the_first_request_every_time()
    {
        using var source = Open(exportMode: true);

        for (var i = 0; i < 40; i++)
        {
            Assert.True(TryDraw(source, i * 100, out var red), $"El fotograma {i} no estaba.");
            AssertFrame(i, red);
        }

        // También salta atrás y adelante sin huecos.
        Assert.True(TryDraw(source, 200, out var back));
        AssertFrame(2, back);
        Assert.True(TryDraw(source, 9100, out var far));
        AssertFrame(9100 % 800 / 100, far);
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void Export_mode_at_30_fps_gives_every_frame_once_in_order()
    {
        using var source = new VideoBackgroundSource(
            FfmpegFactAttribute.FfmpegPath!, fixture.Fast30Path, TinyVideoFixture.Width, TinyVideoFixture.Height, 30, exportMode: true);

        for (var i = 0; i < 90; i++)
        {
            Assert.True(TryDraw(source, FurSing.Core.Timing.VideoFrames.TimeMs(i, 30), out var red), $"El fotograma {i} no estaba.");
            AssertFrame(i % 30, red);
        }
    }

    [Fact]
    public async Task Disposing_wakes_a_Draw_that_waits_for_a_frame_in_export_mode()
    {
        // Un «ffmpeg» que no responde ni termina: el cuadro nunca llega.
        var stalled = Path.Combine(fixture.Directory, "ffmpeg.cmd");
        File.WriteAllText(stalled, "@echo off\r\nfor %%a in (%*) do if \"%%a\"==\"pipe:1\" ping -n 120 127.0.0.1 >nul\r\n");
        var source = new VideoBackgroundSource(stalled, fixture.VideoPath, 64, 48, 10, exportMode: true);
        var drawing = Task.Run(() => TryDraw(source, 0, out _));
        var clock = Stopwatch.StartNew();
        while (source.ProcessId is null)
        {
            Assert.True(clock.Elapsed < Patience, "El proceso no arrancó.");
            Thread.Sleep(5);
        }

        var disposing = Task.Run(source.Dispose);

        await Task.WhenAny(Task.WhenAll(disposing, drawing), Task.Delay(Patience));
        Assert.True(drawing.IsCompleted && disposing.IsCompleted, "Dispose no despertó a Draw.");
        Assert.False(await drawing);
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void Disposing_leaves_no_ffmpeg_process()
    {
        var source = Open();
        Frame(source, 100);
        var id = source.ProcessId;
        Assert.NotNull(id);

        source.Dispose();

        Assert.Null(source.ProcessId);
        Assert.True(HasExited(id.Value));
        Assert.False(TryDraw(source, 100, out _));
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void Disposing_in_export_mode_leaves_no_process()
    {
        var source = Open(exportMode: true);
        Assert.True(TryDraw(source, 0, out _));
        var id = source.ProcessId!.Value;

        source.Dispose();

        Assert.True(HasExited(id));
    }

    [FfmpegFact]
    public void A_file_that_is_not_a_video_only_makes_Draw_return_false()
    {
        using var preview = Open(path: fixture.NotAVideoPath);
        using var export = Open(exportMode: true, path: fixture.NotAVideoPath);

        Assert.False(TryDraw(export, 0, out _));
        Assert.False(TryDraw(export, 5000, out _));

        for (var i = 0; i < 40; i++)
        {
            Assert.False(TryDraw(preview, i * 100, out _));
            Thread.Sleep(10);
        }
    }

    [FfmpegFact]
    public void A_missing_file_only_makes_Draw_return_false()
    {
        using var export = Open(exportMode: true, path: Path.Combine(fixture.Directory, "no-existe.mp4"));

        Assert.False(TryDraw(export, 0, out _));
    }

    [Fact]
    public void A_missing_ffmpeg_only_makes_Draw_return_false()
    {
        using var export = new VideoBackgroundSource(
            Path.Combine(fixture.Directory, "sin-ffmpeg.exe"), fixture.VideoPath, 64, 48, 10, exportMode: true);
        using var preview = new VideoBackgroundSource(
            Path.Combine(fixture.Directory, "sin-ffmpeg.exe"), fixture.VideoPath, 64, 48, 10);

        Assert.False(TryDraw(export, 0, out _));
        for (var i = 0; i < 20; i++)
        {
            Assert.False(TryDraw(preview, i * 100, out _));
            Thread.Sleep(10);
        }
    }

    [FfmpegFact(NeedsFfprobe = true)]
    public void The_duration_is_read_from_the_video()
    {
        Assert.InRange(VideoDurationProbe.ReadDurationMs(FfmpegFactAttribute.FfmpegPath!, fixture.VideoPath), 790, 810);
        Assert.Equal(0, VideoDurationProbe.ReadDurationMs(FfmpegFactAttribute.FfmpegPath!, fixture.NotAVideoPath));
    }

    [FfmpegFact]
    public void The_duration_is_read_from_the_ffmpeg_banner_when_there_is_no_ffprobe()
    {
        // ffmpeg copiado solo a una carpeta sin ffprobe no es necesario: se prueba el análisis del texto que ffmpeg escribe.
        var banner = new StringBuilder();
        using var process = Process.Start(new ProcessStartInfo(FfmpegFactAttribute.FfmpegPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            ArgumentList = { "-hide_banner", "-i", fixture.VideoPath },
        })!;
        banner.Append(process.StandardError.ReadToEnd());
        process.WaitForExit();

        Assert.InRange(VideoDurationProbe.ParseBanner(banner.ToString()) ?? 0, 790, 810);
    }

    private static bool HasExited(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }
}
