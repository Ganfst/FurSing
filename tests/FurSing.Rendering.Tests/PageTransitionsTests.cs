using FurSing.Core.Model;

namespace FurSing.Rendering.Tests;

/// <summary>Las transiciones de página como función pura de los tiempos de la página.</summary>
public class PageTransitionsTests
{
    [Theory]
    [InlineData(300, 0, 3600, 300)]
    [InlineData(300, 0, 900, 300)]
    [InlineData(300, 0, 899, 299)]
    [InlineData(300, 0, 600, 200)]
    [InlineData(300, 1000, 1002, 0)]
    [InlineData(0, 0, 3600, 0)]
    [InlineData(5000, 0, 60000, 2000)]
    [InlineData(300, 500, 100, 0)]
    public void The_duration_is_reduced_to_a_third_of_a_short_page(int transitionMs, int show, int hide, int expected) =>
        Assert.Equal(expected, PageTransitions.DurationMs(transitionMs, show, hide));

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(2000)]
    [InlineData(3599)]
    public void None_leaves_the_page_untouched_at_any_time(int t) =>
        Assert.True(PageTransitions.At(PageTransition.None, PageTransition.None, 300, 0, 3600, t).IsIdentity);

    [Fact]
    public void A_zero_duration_behaves_as_none()
    {
        foreach (var kind in Enum.GetValues<PageTransition>())
        {
            Assert.True(PageTransitions.At(kind, kind, 0, 0, 3600, 0).IsIdentity);
            Assert.True(PageTransitions.At(kind, kind, 0, 0, 3600, 3599).IsIdentity);
        }
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(150, 0.75)]
    [InlineData(300, 1.0)]
    [InlineData(1000, 1.0)]
    public void Fade_in_eases_out(int t, double opacity)
    {
        var state = PageTransitions.At(PageTransition.Fade, PageTransition.None, 300, 0, 3600, t);
        Assert.Equal(opacity, state.Opacity, 6);
        Assert.Equal(0, state.OffsetRows);
        Assert.Equal(1, state.Scale);
    }

    [Theory]
    [InlineData(3299, 1.0)]
    [InlineData(3300, 1.0)]
    [InlineData(3450, 0.75)]
    [InlineData(3599, 0.0067)]
    public void Fade_out_eases_in(int t, double opacity)
    {
        var state = PageTransitions.At(PageTransition.None, PageTransition.Fade, 300, 0, 3600, t);
        Assert.Equal(opacity, state.Opacity, 4);
    }

    [Fact]
    public void Each_side_uses_only_its_own_kind()
    {
        Assert.True(PageTransitions.At(PageTransition.None, PageTransition.Fade, 300, 0, 3600, 0).IsIdentity);
        Assert.True(PageTransitions.At(PageTransition.Fade, PageTransition.None, 300, 0, 3600, 3599).IsIdentity);
        Assert.Equal(0, PageTransitions.At(PageTransition.Fade, PageTransition.Zoom, 300, 0, 3600, 0).Opacity);
        Assert.Equal(PageTransitions.ZoomFrom, PageTransitions.At(PageTransition.Fade, PageTransition.Zoom, 300, 0, 3600, 3600).Scale, 6);
    }

    [Fact]
    public void Slides_rise_into_place_and_keep_rising_on_exit()
    {
        var up = PageTransition.SlideUp;
        var inStart = PageTransitions.At(up, up, 300, 0, 3600, 0);
        var outEnd = PageTransitions.At(up, up, 300, 0, 3600, 3600);
        Assert.Equal(PageTransitions.SlideRows, inStart.OffsetRows, 6);
        Assert.Equal(-PageTransitions.SlideRows, outEnd.OffsetRows, 6);
        Assert.Equal(0, inStart.Opacity);
        Assert.Equal(0, outEnd.Opacity, 6);

        var down = PageTransition.SlideDown;
        Assert.Equal(-PageTransitions.SlideRows, PageTransitions.At(down, down, 300, 0, 3600, 0).OffsetRows, 6);
        Assert.Equal(PageTransitions.SlideRows, PageTransitions.At(down, down, 300, 0, 3600, 3600).OffsetRows, 6);
    }

    [Fact]
    public void Zoom_scales_between_85_and_100_percent_with_the_opacity()
    {
        var zoom = PageTransition.Zoom;
        var start = PageTransitions.At(zoom, zoom, 300, 0, 3600, 0);
        var half = PageTransitions.At(zoom, zoom, 300, 0, 3600, 150);
        Assert.Equal(0.85, start.Scale, 6);
        Assert.Equal(0.85 + 0.15 * 0.75, half.Scale, 6);
        Assert.Equal(0.75, half.Opacity, 6);
        Assert.Equal(0, half.OffsetRows);
    }

    [Theory]
    [InlineData(PageTransition.Fade)]
    [InlineData(PageTransition.SlideUp)]
    [InlineData(PageTransition.SlideDown)]
    [InlineData(PageTransition.Zoom)]
    public void The_opacity_only_rises_on_entrance_and_only_falls_on_exit(PageTransition kind)
    {
        var previous = -1.0;
        for (var t = 0; t <= 300; t++)
        {
            var opacity = PageTransitions.At(kind, kind, 300, 0, 3600, t).Opacity;
            Assert.InRange(opacity, previous, 1);
            previous = opacity;
        }

        previous = 2.0;
        for (var t = 3300; t < 3600; t++)
        {
            var opacity = PageTransitions.At(kind, kind, 300, 0, 3600, t).Opacity;
            Assert.InRange(opacity, 0, previous);
            previous = opacity;
        }
    }

    [Fact]
    public void A_short_page_shrinks_both_transitions_so_they_never_overlap()
    {
        // 600 ms visibles con 300 de transición: cada una dura 200 y en medio la página está entera.
        var fade = PageTransition.Fade;
        Assert.Equal(1, PageTransitions.At(fade, fade, 300, 1000, 1600, 1200).Opacity, 6);
        Assert.True(PageTransitions.At(fade, fade, 300, 1000, 1600, 1300).IsIdentity);
        Assert.True(PageTransitions.At(fade, fade, 300, 1000, 1600, 1399).IsIdentity);
        Assert.Equal(1, PageTransitions.At(fade, fade, 300, 1000, 1600, 1400).Opacity, 6);
        Assert.InRange(PageTransitions.At(fade, fade, 300, 1000, 1600, 1500).Opacity, 0.01, 0.99);
        Assert.Equal(0, PageTransitions.At(fade, fade, 300, 1000, 1600, 1000).Opacity);
    }
}
