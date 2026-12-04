using FurSing.Media.Background;

namespace FurSing.Media.Tests;

public class VideoBackgroundArgumentsTests
{
    [Fact]
    public void Build_loops_the_video_covers_the_frame_and_writes_raw_bgra_without_audio()
    {
        var args = VideoBackgroundArguments.Build("mi video.mp4", 1280, 720, 30, 2500);

        Assert.Equal("mi video.mp4", args[args.ToList().IndexOf("-i") + 1]);
        Assert.Equal("-1", args[args.ToList().IndexOf("-stream_loop") + 1]);
        Assert.Equal("2.5", args[args.ToList().IndexOf("-ss") + 1]);
        Assert.Contains("-an", args);
        Assert.Equal("bgra", args[args.ToList().IndexOf("-pix_fmt") + 1]);
        Assert.Equal("rawvideo", args[args.ToList().IndexOf("-f") + 1]);
        Assert.Equal("pipe:1", args[^1]);

        var filter = args[args.ToList().IndexOf("-vf") + 1];
        Assert.Contains("fps=30", filter);
        Assert.Contains("scale=1280:720:force_original_aspect_ratio=increase", filter);
        Assert.Contains("crop=1280:720", filter);
    }

    [Fact]
    public void Build_seeks_before_the_input_so_the_start_is_not_decoded_frame_by_frame()
    {
        var args = VideoBackgroundArguments.Build("v.mp4", 64, 48, 10, 0).ToList();

        Assert.True(args.IndexOf("-ss") < args.IndexOf("-i"));
        Assert.True(args.IndexOf("-stream_loop") < args.IndexOf("-i"));
    }

    [Theory]
    [InlineData(0, 10, 10, 0)]
    [InlineData(-1, 10, 10, 0)]
    [InlineData(10, 0, 10, 0)]
    [InlineData(10, 10, 0, 0)]
    [InlineData(10, 10, 10, -5)]
    public void Build_rejects_invalid_numbers(int width, int height, int fps, int startMs)
    {
        Assert.ThrowsAny<ArgumentException>(() => VideoBackgroundArguments.Build("v.mp4", width, height, fps, startMs));
    }

    [Theory]
    [InlineData("  Duration: 00:00:00.80, start: 0.000000, bitrate: 1 kb/s", 800)]
    [InlineData("Duration: 01:02:03.50,", 3723500)]
    [InlineData("Duration: 00:03:30,", 210000)]
    [InlineData("Duration: N/A, bitrate: N/A", null)]
    [InlineData("sin duracion", null)]
    [InlineData("", null)]
    public void ParseBanner_reads_the_duration_line_of_ffmpeg(string text, int? expected)
    {
        Assert.Equal(expected, VideoDurationProbe.ParseBanner(text));
    }

    [Theory]
    [InlineData("0.800000\n", 800)]
    [InlineData("215.4\r\n", 215400)]
    [InlineData("\nN/A\n12\n", 12000)]
    [InlineData("N/A", null)]
    [InlineData("0", null)]
    [InlineData("-3", null)]
    [InlineData("", null)]
    public void ParseSeconds_reads_the_number_ffprobe_writes(string text, int? expected)
    {
        Assert.Equal(expected, VideoDurationProbe.ParseSeconds(text));
    }
}
