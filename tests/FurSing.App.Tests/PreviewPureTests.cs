using FurSing.App.Preview;

namespace FurSing.App.Tests;

public sealed class PreviewSurfaceSizeTests
{
    [Theory]
    [InlineData(PreviewQuality.Original, 1280, 720, 1280, 720)]
    [InlineData(PreviewQuality.Half, 1280, 720, 640, 360)]
    [InlineData(PreviewQuality.Quarter, 1280, 720, 320, 180)]
    [InlineData(PreviewQuality.Half, 801, 451, 400, 225)]
    [InlineData(PreviewQuality.Quarter, 7, 5, 2, 2)]
    [InlineData(PreviewQuality.Half, 3, 3, 2, 2)]
    [InlineData(PreviewQuality.Original, 1, 1, 2, 2)]
    public void Surface_is_a_fraction_of_the_frame_and_never_under_two_pixels(
        PreviewQuality quality, int width, int height, int expectedWidth, int expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight), PreviewSurfaceSize.For(quality, width, height));
    }
}

public sealed class FramePacingTests
{
    /// <summary>Cuadros que se pintan en un segundo sobre una pantalla de <paramref name="hz"/> Hz.</summary>
    private static (int Painted, int Displayed) OneSecond(int fps, double hz, double start = 0)
    {
        var pacing = new FramePacing();
        var painted = 0;
        var displayed = 0;
        for (var t = start; t < start + 1000 - 1e-6; t += 1000 / hz)
        {
            displayed++;
            if (pacing.ShouldPaint(t, fps))
                painted++;
        }

        return (painted, displayed);
    }

    [Theory]
    [InlineData(15, 60)]
    [InlineData(24, 60)]
    [InlineData(30, 60)]
    [InlineData(60, 60)]
    [InlineData(15, 144)]
    [InlineData(24, 144)]
    [InlineData(30, 144)]
    [InlineData(60, 144)]
    [InlineData(24, 75)]
    [InlineData(30, 120)]
    [InlineData(60, 120)]
    [InlineData(15, 30)]
    [InlineData(24, 30)]
    public void Paints_the_asked_rate_within_one_when_the_display_allows(int fps, int hz)
    {
        var (painted, _) = OneSecond(fps, hz);
        Assert.InRange(painted, fps - 1, fps + 1);
    }

    [Theory]
    [InlineData(30, 24)]
    [InlineData(60, 30)]
    [InlineData(60, 50)]
    public void Never_paints_more_than_the_display_offers(int fps, int hz)
    {
        var (painted, displayed) = OneSecond(fps, hz);
        Assert.True(painted <= displayed);
        // Con una pantalla más lenta que lo pedido se pinta en casi todos sus cuadros.
        Assert.True(painted >= displayed - 1);
    }

    [Fact]
    public void The_first_frame_is_always_painted_and_reset_starts_over()
    {
        var pacing = new FramePacing();
        Assert.True(pacing.ShouldPaint(5000, 30));
        Assert.False(pacing.ShouldPaint(5010, 30));
        pacing.Reset();
        Assert.True(pacing.ShouldPaint(5011, 30));
    }

    [Fact]
    public void After_a_long_stall_it_does_not_try_to_catch_up()
    {
        var pacing = new FramePacing();
        Assert.True(pacing.ShouldPaint(0, 30));
        Assert.True(pacing.ShouldPaint(2000, 30));
        Assert.False(pacing.ShouldPaint(2016.7, 30));
        Assert.True(pacing.ShouldPaint(2033.4, 30));
    }

    [Fact]
    public void Changing_the_rate_applies_from_the_next_frame()
    {
        var pacing = new FramePacing();
        Assert.True(pacing.ShouldPaint(0, 15));
        Assert.True(pacing.ShouldPaint(66.7, 15));
        Assert.False(pacing.ShouldPaint(83.3, 60));
        Assert.True(pacing.ShouldPaint(133.4, 60));
    }

    [Fact]
    public void A_whole_second_holds_when_it_does_not_start_at_zero()
    {
        var (painted, _) = OneSecond(24, 60, start: 123456.789);
        Assert.InRange(painted, 23, 25);
    }
}

public sealed class SmoothClockTests
{
    [Fact]
    public void Paused_returns_the_player_position_unchanged()
    {
        var clock = new SmoothClock();
        Assert.Equal(1234, clock.Read(1234, 0, playing: false));
        Assert.Equal(1234, clock.Read(1234, 500, playing: false));
        Assert.Equal(900, clock.Read(900, 600, playing: false));
    }

    [Fact]
    public void First_read_after_play_starts_at_the_player_position()
    {
        var clock = new SmoothClock();
        Assert.Equal(5000, clock.Read(5000, 100, playing: true));
    }

    [Fact]
    public void Interpolates_between_steps_of_the_player()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        Assert.Equal(1000, clock.Read(1000, 0, true));
        Assert.Equal(1016, clock.Read(1000, 16, true));
        Assert.Equal(1033, clock.Read(1000, 33, true));
        Assert.Equal(1050, clock.Read(1050, 50, true));
        Assert.Equal(1066, clock.Read(1050, 66, true));
    }

    [Fact]
    public void Never_runs_ahead_of_the_player_by_more_than_the_limit()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        Assert.Equal(1100, clock.Read(1000, 100, true));
        Assert.Equal(1100, clock.Read(1000, 700, true));
        Assert.Equal(1100, clock.Read(1000, 9000, true));
    }

    [Fact]
    public void Never_goes_backwards_when_the_player_lags_the_estimate()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        var last = clock.Read(1000, 90, true);
        Assert.Equal(1090, last);

        // El reproductor llega con un paso menor que lo estimado.
        var next = clock.Read(1060, 100, true);
        Assert.True(next >= last);
        for (var t = 110; t <= 400; t += 10)
        {
            var value = clock.Read(1060 + (t - 100) / 3 / 10 * 10, t, true);
            Assert.True(value >= next, "retrocedió en t=" + t);
            next = value;
        }
    }

    [Fact]
    public void Small_backward_noise_from_the_player_is_ignored()
    {
        var clock = new SmoothClock();
        clock.Read(2000, 0, true);
        var a = clock.Read(2000, 40, true);
        var b = clock.Read(1990, 45, true);
        Assert.True(b >= a);
        Assert.True(b <= 2000 + SmoothClock.MaxAheadMs);
    }

    [Fact]
    public void A_seek_backwards_is_followed_at_once()
    {
        var clock = new SmoothClock();
        clock.Read(10_000, 0, true);
        clock.Read(10_000, 50, true);
        Assert.Equal(2000, clock.Read(2000, 60, true));
        Assert.Equal(2016, clock.Read(2000, 76, true));
    }

    [Fact]
    public void A_seek_forwards_is_followed_at_once()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        Assert.Equal(30_000, clock.Read(30_000, 20, true));
    }

    [Fact]
    public void Reset_makes_the_next_read_exact()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        clock.Read(1000, 90, true);
        clock.Reset();
        Assert.Equal(950, clock.Read(950, 100, true));
    }

    [Fact]
    public void A_pause_stops_the_clock_and_the_resume_starts_from_the_player()
    {
        var clock = new SmoothClock();
        clock.Read(1000, 0, true);
        clock.Read(1000, 80, true);
        Assert.Equal(1000, clock.Read(1000, 90, playing: false));
        Assert.Equal(1000, clock.Read(1000, 5000, playing: true));
        Assert.Equal(1040, clock.Read(1000, 5040, playing: true));
    }

    [Fact]
    public void Stays_within_the_limit_of_the_real_position_over_a_long_run()
    {
        // Un reproductor que avanza en saltos de 23 ms con la realidad a 1 ms por ms.
        var clock = new SmoothClock();
        var previous = int.MinValue;
        for (var t = 0; t < 5000; t++)
        {
            var real = 3000 + t;
            var stepped = 3000 + t / 23 * 23;
            var value = clock.Read(stepped, t, true);
            Assert.True(value >= previous);
            Assert.True(value <= real + SmoothClock.MaxAheadMs, "t=" + t);
            Assert.True(value >= stepped);
            previous = value;
        }
    }
}
