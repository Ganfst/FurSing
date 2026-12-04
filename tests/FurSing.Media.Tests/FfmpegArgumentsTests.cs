using FurSing.Media.Export;

namespace FurSing.Media.Tests;

public class FfmpegArgumentsTests
{
    private static VideoExportRequest Request(string encoder = "libx264", int width = 1920, int height = 1080,
        int fps = 30, int durationMs = 5000, string title = "Título", string artist = "Artista", string album = "Álbum") =>
        new("ffmpeg.exe", @"C:\música\a b.mp3", @"C:\out\v.mp4", width, height, fps, durationMs, title, artist, album, encoder);

    [Fact]
    public void Libx264_ProducesExactList()
    {
        var args = FfmpegArguments.Build(Request());

        string[] expected =
        [
            "-y", "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pixel_format", "bgra",
            "-video_size", "1920x1080", "-framerate", "30", "-i", "pipe:0", "-i", @"C:\música\a b.mp3",
            "-map", "0:v:0", "-map", "1:a:0", "-c:v", "libx264", "-preset", "medium", "-crf", "18",
            "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart",
            "-metadata", "title=Título", "-metadata", "artist=Artista", "-metadata", "album=Álbum",
            @"C:\out\v.mp4",
        ];
        Assert.Equal(expected, args);
    }

    [Fact]
    public void H264Mf_UsesBitrate()
    {
        var args = FfmpegArguments.Build(Request("h264_mf", 1280, 720, 25));

        string[] expected =
        [
            "-y", "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pixel_format", "bgra",
            "-video_size", "1280x720", "-framerate", "25", "-i", "pipe:0", "-i", @"C:\música\a b.mp3",
            "-map", "0:v:0", "-map", "1:a:0", "-c:v", "h264_mf", "-b:v", "8M",
            "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart",
            "-metadata", "title=Título", "-metadata", "artist=Artista", "-metadata", "album=Álbum",
            @"C:\out\v.mp4",
        ];
        Assert.Equal(expected, args);
    }

    [Fact]
    public void EmptyMetadata_IsOmitted()
    {
        var args = FfmpegArguments.Build(Request(title: "", artist: "X", album: ""));

        Assert.DoesNotContain("title=", string.Join(' ', args));
        Assert.DoesNotContain("album=", string.Join(' ', args));
        Assert.Contains("artist=X", args);
        Assert.Equal(1, args.Count(a => a == "-metadata"));
    }

    [Theory]
    [InlineData(161, 90, 30, 1000)]
    [InlineData(160, 91, 30, 1000)]
    [InlineData(14, 90, 30, 1000)]
    [InlineData(160, 14, 30, 1000)]
    [InlineData(160, 90, 0, 1000)]
    [InlineData(160, 90, 121, 1000)]
    [InlineData(160, 90, 30, 0)]
    public void InvalidValues_Throw(int width, int height, int fps, int durationMs)
    {
        Assert.Throws<ArgumentException>(() => FfmpegArguments.Build(Request(width: width, height: height, fps: fps, durationMs: durationMs)));
    }

    [Fact]
    public void OutputSameAsAudio_Throws_CaseInsensitive()
    {
        var request = Request() with { AudioPath = @"C:\out\V.MP4" };

        Assert.Throws<ArgumentException>(() => FfmpegArguments.Build(request));
    }

    [Fact]
    public void UnknownEncoder_Throws()
    {
        Assert.Throws<ArgumentException>(() => FfmpegArguments.Build(Request("nvenc")));
    }
}
