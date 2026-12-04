using FurSing.App.Preview;
using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.App.Tests;

public sealed class BackgroundPreviewPureTests
{
    [Theory]
    [InlineData(PreviewQuality.Original, 1280, 720)]
    [InlineData(PreviewQuality.Half, 640, 360)]
    [InlineData(PreviewQuality.Quarter, 320, 180)]
    public void The_video_size_depends_only_on_the_quality(PreviewQuality quality, int width, int height) =>
        Assert.Equal((width, height), PreviewVideoSize.For(quality));

    [Theory]
    [InlineData(15, 15)]
    [InlineData(24, 24)]
    [InlineData(30, 30)]
    [InlineData(60, 30)]
    public void The_video_rate_is_the_preview_rate_capped_at_30(int previewFps, int expected) =>
        Assert.Equal(expected, PreviewVideoSize.FramesPerSecond(previewFps));

    [Fact]
    public void The_retry_is_bounded_and_can_start_again()
    {
        var retry = new BackgroundRetry();

        var retries = 0;
        while (retry.ShouldRetry(true))
            retries++;

        Assert.Equal(BackgroundRetry.MaxAttempts, retries);
        Assert.False(retry.ShouldRetry(true));

        retry.Reset();
        Assert.True(retry.ShouldRetry(true));
    }

    [Fact]
    public void A_drawn_frame_gives_the_attempts_back()
    {
        var retry = new BackgroundRetry();
        for (var i = 0; i < BackgroundRetry.MaxAttempts; i++)
            retry.ShouldRetry(true);

        Assert.False(retry.ShouldRetry(false));

        Assert.True(retry.ShouldRetry(true));
    }

    [Fact]
    public void The_observed_source_reports_whether_the_last_draw_had_something_and_never_disposes_the_inner_one()
    {
        var inner = new ToggleSource();
        var observed = new ObservedBackgroundSource(inner);
        using var bitmap = new SKBitmap(4, 4);
        using var canvas = new SKCanvas(bitmap);

        inner.Result = false;
        Assert.False(observed.Draw(canvas, 4, 4, 0));
        Assert.True(observed.HadNothing);

        inner.Result = true;
        Assert.True(observed.Draw(canvas, 4, 4, 0));
        Assert.False(observed.HadNothing);

        inner.Result = false;
        observed.Draw(canvas, 4, 4, 0);
        observed.ForgetLastDraw();
        Assert.False(observed.HadNothing);

        observed.Dispose();
        Assert.Equal(0, inner.Disposed);
    }

    private sealed class ToggleSource : IBackgroundSource
    {
        public bool Result { get; set; }

        public int Disposed { get; private set; }

        public bool Draw(SKCanvas canvas, int width, int height, int timeMs) => Result;

        public void Dispose() => Disposed++;
    }
}
