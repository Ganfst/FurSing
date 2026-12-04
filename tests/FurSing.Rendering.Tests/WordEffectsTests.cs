using FurSing.Core.Model;

namespace FurSing.Rendering.Tests;

/// <summary>El estado de dibujo de una palabra como función pura del efecto, sus tiempos y el instante.</summary>
public class WordEffectsTests
{
    private const int Start = 1000;
    private const int End = 3000;

    private static WordEffectState At(WordEffect effect, int t, int start = Start, int end = End) =>
        WordEffects.At(effect, start, end, t);

    [Theory]
    [InlineData(500, 0.0)]
    [InlineData(1000, 0.0)]
    [InlineData(1500, 0.25)]
    [InlineData(2000, 0.5)]
    [InlineData(3000, 1.0)]
    [InlineData(9000, 1.0)]
    public void Wipe_is_the_linear_progress_of_the_word(int t, double fill)
    {
        var state = At(WordEffect.Wipe, t);
        Assert.Equal(fill, state.Fill, 9);
        Assert.Equal(1, state.FillOpacity);
        Assert.Equal(1, state.Scale);
        Assert.Equal(0, state.Bar);
    }

    [Theory]
    [InlineData(999, 0.0)]
    [InlineData(1000, 1.0)]
    [InlineData(1001, 1.0)]
    [InlineData(5000, 1.0)]
    public void Instant_lights_the_whole_word_from_its_start(int t, double fill)
    {
        var state = At(WordEffect.Instant, t);
        Assert.Equal(fill, state.Fill);
        Assert.Equal(1, state.FillOpacity);
        Assert.Equal(1, state.Scale);
    }

    [Theory]
    [InlineData(999, 0.0, 1.0)]
    [InlineData(1000, 1.0, 0.0)]
    [InlineData(1100, 1.0, 0.25)]
    [InlineData(1200, 1.0, 0.5)]
    [InlineData(1400, 1.0, 1.0)]
    [InlineData(2500, 1.0, 1.0)]
    public void Fade_blends_the_highlight_in_at_most_400_ms(int t, double fill, double opacity)
    {
        var state = At(WordEffect.Fade, t);
        Assert.Equal(fill, state.Fill);
        Assert.Equal(opacity, state.FillOpacity, 9);
    }

    [Theory]
    [InlineData(1050, 0.5)]
    [InlineData(1100, 1.0)]
    [InlineData(1200, 1.0)]
    public void Fade_of_a_short_word_takes_its_whole_time(int t, double opacity) =>
        Assert.Equal(opacity, At(WordEffect.Fade, t, 1000, 1100).FillOpacity, 9);

    [Theory]
    [InlineData(1000, 1.0)]
    [InlineData(1110, 1.18)]
    [InlineData(1220, 1.0)]
    [InlineData(2000, 1.0)]
    public void Pop_goes_1_to_118_and_back_during_its_first_220_ms(int t, double scale)
    {
        var state = At(WordEffect.Pop, t);
        Assert.Equal(scale, state.Scale, 9);
        Assert.Equal(1, state.Fill);
    }

    [Fact]
    public void Pop_is_symmetric_around_its_peak_and_idle_before_the_word()
    {
        Assert.InRange(At(WordEffect.Pop, 1055).Scale, 1.01, 1.17);
        Assert.Equal(At(WordEffect.Pop, 1055).Scale, At(WordEffect.Pop, 1165).Scale, 9);
        Assert.Equal(WordEffectState.Idle, At(WordEffect.Pop, 900));
    }

    [Theory]
    [InlineData(900, 0.0, 0.0)]
    [InlineData(1000, 0.0, 0.0)]
    [InlineData(2000, 0.0, 0.5)]
    [InlineData(2999, 0.0, 0.9995)]
    [InlineData(3000, 1.0, 1.0)]
    [InlineData(8000, 1.0, 1.0)]
    public void Underline_keeps_the_text_colour_while_the_bar_grows(int t, double fill, double bar)
    {
        var state = At(WordEffect.Underline, t);
        Assert.Equal(fill, state.Fill);
        Assert.Equal(bar, state.Bar, 9);
        Assert.Equal(1, state.Scale);
    }

    [Theory]
    [InlineData(WordEffect.Wipe)]
    [InlineData(WordEffect.Instant)]
    [InlineData(WordEffect.Fade)]
    [InlineData(WordEffect.Pop)]
    [InlineData(WordEffect.Underline)]
    public void After_its_end_every_effect_shows_the_whole_highlight(WordEffect effect)
    {
        var state = At(effect, 4000);
        Assert.Equal(1, state.Fill);
        Assert.Equal(1, state.FillOpacity);
        Assert.Equal(1, state.Scale);
    }

    [Theory]
    [InlineData(WordEffect.Wipe)]
    [InlineData(WordEffect.Instant)]
    [InlineData(WordEffect.Fade)]
    [InlineData(WordEffect.Pop)]
    [InlineData(WordEffect.Underline)]
    public void Before_its_start_every_effect_leaves_the_word_in_the_text_colour(WordEffect effect)
    {
        var state = At(effect, 500);
        Assert.Equal(0, state.Fill);
        Assert.Equal(1, state.Scale);
        Assert.Equal(0, state.Bar);
    }

    [Theory]
    [InlineData(WordEffect.Wipe)]
    [InlineData(WordEffect.Instant)]
    [InlineData(WordEffect.Fade)]
    [InlineData(WordEffect.Pop)]
    [InlineData(WordEffect.Underline)]
    public void A_word_without_times_is_never_lit(WordEffect effect)
    {
        Assert.Equal(WordEffectState.Idle, WordEffects.At(effect, null, null, 2000));
        Assert.Equal(WordEffectState.Idle, WordEffects.At(effect, 1000, null, 2000));
        Assert.Equal(WordEffectState.Idle, WordEffects.At(effect, null, 3000, 2000));
    }
}
