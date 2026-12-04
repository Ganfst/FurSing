using FurSing.Core.Audio;

namespace FurSing.Core.Tests.Audio;

public class AudioLevelsTests
{
    private static Waveform Peaks(params float[] peaks) => new(peaks, 10);

    private static float[] Spike(int length, int at, float height)
    {
        var peaks = new float[length];
        peaks[at] = height;
        return peaks;
    }

    [Fact]
    public void Silence_gives_zero_everywhere()
    {
        var level = AudioLevels.Create(Peaks(0, 0, 0, 0));

        Assert.All(new[] { -50, 0, 10, 25, 39, 40, 1000 }, t => Assert.Equal(0f, level(t)));
    }

    [Fact]
    public void An_empty_waveform_gives_zero()
    {
        Assert.Equal(0f, AudioLevels.Create(new Waveform([], 10))(0));
    }

    [Fact]
    public void Time_before_the_start_and_after_the_end_gives_zero()
    {
        var level = AudioLevels.Create(Peaks(1, 1, 1));

        Assert.Equal(0f, level(-1));
        Assert.Equal(0f, level(30));
    }

    [Fact]
    public void A_single_peak_rises_fast_and_falls_slowly()
    {
        var level = AudioLevels.Create(new Waveform(Spike(100, 10, 0.8f), 10));

        var before = level(99);
        var atPeak = level(100);
        var rise = level(100) - before;
        var fallAfter100Ms = level(100) - level(200);

        Assert.Equal(0f, before);
        Assert.True(atPeak > 0.2f);
        Assert.True(atPeak < 1f);

        // Sube en un solo tramo lo que tarda en bajar muchos: el ataque es mucho más rápido que la suelta.
        Assert.True(rise > 5 * (fallAfter100Ms / 10));
        for (var t = 110; t < 900; t += 10)
            Assert.True(level(t) <= level(t - 10));

        Assert.True(level(200) > 0.5f * atPeak);
        Assert.True(level(900) < 0.05f);
    }

    [Fact]
    public void A_sustained_sound_reaches_the_loudest_peak_and_is_never_above_one()
    {
        var peaks = Enumerable.Repeat(0.3f, 100).ToArray();
        var level = AudioLevels.Create(new Waveform(peaks, 10));

        Assert.InRange(level(990), 0.97f, 1f);
        for (var t = 0; t < 1000; t += 10)
            Assert.InRange(level(t), 0f, 1f);
    }

    [Fact]
    public void Quiet_and_loud_songs_with_the_same_shape_give_the_same_levels()
    {
        var loud = Enumerable.Range(0, 60).Select(i => i % 10 < 3 ? 1f : 0.2f).ToArray();
        var quiet = loud.Select(p => p * 0.1f).ToArray();

        var a = AudioLevels.Create(new Waveform(loud, 10));
        var b = AudioLevels.Create(new Waveform(quiet, 10));

        for (var t = 0; t < 600; t += 7)
            Assert.Equal(a(t), b(t), 4);
    }

    [Fact]
    public void The_same_waveform_gives_the_same_levels_in_any_order_of_calls()
    {
        var peaks = Enumerable.Range(0, 200).Select(i => (float)Math.Abs(Math.Sin(i * 0.37))).ToArray();
        var times = Enumerable.Range(0, 120).Select(i => i * 17).ToArray();

        var forward = AudioLevels.Create(new Waveform(peaks, 10));
        var expected = times.Select(t => forward(t)).ToArray();

        var shuffled = AudioLevels.Create(new Waveform(peaks, 10));
        var order = times.Select((t, i) => (t, i)).OrderBy(pair => pair.t * 31 % 101).ToArray();
        var actual = new float[times.Length];
        foreach (var (t, i) in order)
            actual[i] = shuffled(t);

        Assert.Equal(expected, actual);
        Assert.Equal(expected, times.Select(t => forward(t)).ToArray());
    }

    [Fact]
    public void Levels_do_not_change_when_the_source_array_is_changed_afterwards()
    {
        var peaks = new float[] { 0, 1, 0, 0 };
        var level = AudioLevels.Create(new Waveform(peaks, 10));
        var before = level(10);

        peaks[1] = 0;

        Assert.Equal(before, level(10));
    }
}
