namespace FurSing.Rendering.Tests;

public class SlideshowTimingTests
{
    [Theory]
    // tiempo, cantidad, segundos, fundido, actual, siguiente, opacidad
    [InlineData(0, 3, 8, 800, 0, -1, 0)]
    [InlineData(7199, 3, 8, 800, 0, -1, 0)]
    [InlineData(7200, 3, 8, 800, 0, 1, 0)]
    [InlineData(7600, 3, 8, 800, 0, 1, 0.5)]
    [InlineData(7999, 3, 8, 800, 0, 1, 0.99875)]
    [InlineData(8000, 3, 8, 800, 1, -1, 0)]
    [InlineData(16000, 3, 8, 800, 2, -1, 0)]
    [InlineData(23600, 3, 8, 800, 2, 0, 0.5)]
    [InlineData(24000, 3, 8, 800, 0, -1, 0)]
    [InlineData(248000, 3, 8, 800, 1, -1, 0)]
    // Con corte no hay fundido.
    [InlineData(7999, 3, 8, 0, 0, -1, 0)]
    // Con una sola imagen nunca hay fundido.
    [InlineData(7900, 1, 8, 800, 0, -1, 0)]
    [InlineData(123456, 1, 8, 800, 0, -1, 0)]
    // Fundido tan largo como el turno: empieza al principio.
    [InlineData(0, 2, 2, 3000, 0, 1, 0)]
    [InlineData(1000, 2, 2, 3000, 0, 1, 0.5)]
    // Fuera de límites: los segundos se llevan a su rango y un tiempo negativo vale 0.
    [InlineData(-500, 2, 8, 800, 0, -1, 0)]
    [InlineData(1750, 2, 0.1, 500, 0, 1, 0.5)]
    public void Picks_the_images_and_the_opacity_of_the_one_coming_in(
        int timeMs, int count, double seconds, int transitionMs, int current, int next, double opacity)
    {
        var frame = SlideshowTiming.At(timeMs, count, seconds, transitionMs);

        Assert.Equal(current, frame.Current);
        Assert.Equal(next, frame.Next);
        Assert.Equal(opacity, frame.NextOpacity, 4);
    }

    [Fact]
    public void Without_images_there_is_nothing_to_show()
    {
        Assert.Equal(new SlideshowFrame(-1, -1, 0), SlideshowTiming.At(1000, 0, 8, 800));
    }

    [Fact]
    public void The_opacity_only_grows_during_a_fade_and_starts_over_at_the_next_slot()
    {
        var last = -1.0;
        for (var t = 7200; t < 8000; t += 10)
        {
            var frame = SlideshowTiming.At(t, 4, 8, 800);
            Assert.InRange(frame.NextOpacity, last, 1);
            last = frame.NextOpacity;
        }

        Assert.Equal(0, SlideshowTiming.At(8000, 4, 8, 800).NextOpacity);
    }
}
