using FurSing.Core.Timing;

namespace FurSing.Core.Tests.Timing;

public class VideoFramesTests
{
    [Theory]
    [InlineData(1000, 30, 30)]
    [InlineData(1001, 30, 31)]     // un milisegundo más ya pide otro fotograma
    [InlineData(215_000, 30, 6450)]
    [InlineData(20_050, 30, 602)]  // 601,5 redondea hacia arriba
    [InlineData(33, 30, 1)]
    [InlineData(0, 30, 1)]         // nunca cero fotogramas
    [InlineData(1000, 24, 24)]
    [InlineData(1000, 60, 60)]
    public void Count_rounds_up_and_is_never_zero(int durationMs, int fps, int expected)
    {
        Assert.Equal(expected, VideoFrames.Count(durationMs, fps));
    }

    [Theory]
    [InlineData(0, 30, 0)]
    [InlineData(1, 30, 33)]
    [InlineData(30, 30, 1000)]
    [InlineData(45, 30, 1500)]
    [InlineData(1, 24, 41)]
    [InlineData(6449, 30, 214_966)]
    public void Time_is_the_start_of_the_frame(int frameIndex, int fps, int expected)
    {
        Assert.Equal(expected, VideoFrames.TimeMs(frameIndex, fps));
    }

    [Fact]
    public void Every_frame_falls_inside_the_duration_it_was_counted_for()
    {
        foreach (var fps in new[] { 24, 25, 30, 60 })
        {
            foreach (var durationMs in new[] { 1, 999, 1000, 20_050, 215_000 })
            {
                var count = VideoFrames.Count(durationMs, fps);

                Assert.True(VideoFrames.TimeMs(count - 1, fps) < durationMs, $"{durationMs} ms a {fps} fps");
                Assert.True(VideoFrames.TimeMs(count, fps) >= durationMs, $"{durationMs} ms a {fps} fps");
            }
        }
    }

    [Fact]
    public void Invalid_arguments_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoFrames.Count(-1, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoFrames.Count(1000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoFrames.TimeMs(-1, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoFrames.TimeMs(0, 0));
    }
}
