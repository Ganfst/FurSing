using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>La transición de página dibujada: propiedades de los píxeles que valen con cualquier fuente.</summary>
public class PageTransitionPixelsTests
{
    private const int W = 640;
    private const int H = 360;

    // Una palabra de 1000 a 3000: la página se ve de 0 a 3600 (entra en 0, sale en 3300).
    private static List<LyricLine> Song() => [Line(true, Word("MMMM", 1000, 3000))];

    private static KaraokeStyle StyleOf(PageTransition pageIn, PageTransition pageOut, int transitionMs = 300) => new()
    {
        FontSize = 200,
        TextColor = new RgbColor(255, 255, 255),
        HighlightColor = new RgbColor(255, 0, 0),
        LinesToDisplay = 1,
        PageIn = pageIn,
        PageOut = pageOut,
        TransitionMs = transitionMs,
    };

    private static SKBitmap Frame(KaraokeStyle style, int t, List<LyricLine>? lines = null) =>
        RenderFrame(W, H, lines ?? Song(), style, t);

    private static SKBitmap Background(KaraokeStyle style, int t) => RenderFrame(W, H, [], style, t);

    [Fact]
    public void A_faded_page_at_half_progress_has_about_half_the_ink()
    {
        // Con la curva de frenado p = 0,5 en 88 ms de la entrada; con la de aceleración, en 3512 ms de la salida.
        foreach (var t in new[] { 88, 3512 })
        {
            using var fading = Frame(StyleOf(PageTransition.Fade, PageTransition.Fade), t);
            using var whole = Frame(StyleOf(PageTransition.None, PageTransition.None), t);
            using var empty = Background(StyleOf(PageTransition.None, PageTransition.None), t);

            var ratio = PixelDiff.Total(fading, empty) / (double)PixelDiff.Total(whole, empty);
            Assert.InRange(ratio, 0.45, 0.55);
        }
    }

    [Fact]
    public void A_page_outside_its_transitions_is_drawn_exactly_as_without_them()
    {
        foreach (var kind in Enum.GetValues<PageTransition>())
        {
            using var with = Frame(StyleOf(kind, kind), 1500);
            using var without = Frame(StyleOf(PageTransition.None, PageTransition.None), 1500);
            Assert.Equal(without.Bytes, with.Bytes);
        }
    }

    [Fact]
    public void Zero_milliseconds_draws_the_page_whole_at_its_first_instant()
    {
        using var zero = Frame(StyleOf(PageTransition.Zoom, PageTransition.Zoom, 0), 0);
        using var none = Frame(StyleOf(PageTransition.None, PageTransition.None), 0);
        Assert.Equal(none.Bytes, zero.Bytes);
    }

    [Fact]
    public void A_fade_starts_and_ends_on_the_empty_frame_and_none_does_not()
    {
        using var empty = Background(StyleOf(PageTransition.Fade, PageTransition.Fade), 0);
        using var first = Frame(StyleOf(PageTransition.Fade, PageTransition.Fade), 0);
        using var none = Frame(StyleOf(PageTransition.None, PageTransition.None), 0);

        Assert.Equal(empty.Bytes, first.Bytes);
        Assert.NotEqual(empty.Bytes, none.Bytes);
    }

    [Fact]
    public void Slide_up_enters_from_below_and_leaves_upwards_and_slide_down_does_the_opposite()
    {
        using var rest = Frame(StyleOf(PageTransition.None, PageTransition.None), 88);
        using var empty = Background(StyleOf(PageTransition.None, PageTransition.None), 88);
        var restTop = PixelDiff.Bounds(rest, empty, 150)!.Value.Top;

        using var upIn = Frame(StyleOf(PageTransition.SlideUp, PageTransition.None), 88);
        using var downIn = Frame(StyleOf(PageTransition.SlideDown, PageTransition.None), 88);
        var upShift = PixelDiff.Bounds(upIn, empty, 150)!.Value.Top - restTop;
        var downShift = PixelDiff.Bounds(downIn, empty, 150)!.Value.Top - restTop;
        Assert.InRange(upShift, 12, 40);
        Assert.InRange(downShift, -40, -12);

        using var upOut = Frame(StyleOf(PageTransition.None, PageTransition.SlideUp), 3512);
        using var downOut = Frame(StyleOf(PageTransition.None, PageTransition.SlideDown), 3512);
        Assert.InRange(PixelDiff.Bounds(upOut, empty, 150)!.Value.Top - restTop, -40, -12);
        Assert.InRange(PixelDiff.Bounds(downOut, empty, 150)!.Value.Top - restTop, 12, 40);
    }

    [Fact]
    public void Zoom_shrinks_the_block_about_its_centre()
    {
        using var rest = Frame(StyleOf(PageTransition.None, PageTransition.None), 88);
        using var zoom = Frame(StyleOf(PageTransition.Zoom, PageTransition.None), 88);
        using var empty = Background(StyleOf(PageTransition.None, PageTransition.None), 88);

        var a = PixelDiff.Bounds(rest, empty, 150)!.Value;
        var b = PixelDiff.Bounds(zoom, empty, 150)!.Value;
        Assert.InRange((b.Right - b.Left) / (double)(a.Right - a.Left), 0.88, 0.96);
        Assert.InRange(((b.Left + b.Right) - (a.Left + a.Right)) / 2.0, -3, 3);
        Assert.InRange(((b.Top + b.Bottom) - (a.Top + a.Bottom)) / 2.0, -3, 3);
    }

    [Theory]
    [InlineData(WordEffect.Wipe)]
    [InlineData(WordEffect.Instant)]
    [InlineData(WordEffect.Fade)]
    [InlineData(WordEffect.Pop)]
    [InlineData(WordEffect.Underline)]
    public void Shadow_outline_fill_highlight_and_bars_all_follow_the_page_opacity(WordEffect effect)
    {
        // Una palabra ya empezada, con sombra y contorno, en el primer milisegundo de una entrada: si algo se dibujara
        // fuera de la capa de la página se vería sobre el fondo vacío.
        var lines = new List<LyricLine> { Line(true, Word("MMMM", 0, 2000)) };
        var style = StyleOf(PageTransition.Fade, PageTransition.Fade);
        style.WordEffect = effect;
        style.ShadowOffset = 6;
        style.ShadowBlur = 3;
        style.OutlineWidth = 10;

        using var frame = Frame(style, 1, lines);
        using var empty = Background(style, 1);
        Assert.InRange(PixelDiff.Max(frame, empty), 0, 3);
    }

    [Fact]
    public void A_transition_during_a_wipe_keeps_the_highlight_on_the_right_part_of_the_word()
    {
        var lines = new List<LyricLine> { Line(true, Word("MMMM", 100, 400)) };
        using var fading = Frame(StyleOf(PageTransition.Fade, PageTransition.Fade), 200, lines);
        using var whole = Frame(StyleOf(PageTransition.None, PageTransition.None), 200, lines);

        static bool Red(SKColor c) => c.Red > 150 && c.Green < 60 && c.Blue < 90;
        var a = PixelDiff.Bounds(fading, Red)!.Value;
        var b = PixelDiff.Bounds(whole, Red)!.Value;
        Assert.InRange(a.Left, b.Left - 1, b.Left + 1);
        Assert.InRange(a.Right, b.Right - 1, b.Right + 1);
        Assert.InRange(a.Top, b.Top - 1, b.Top + 1);
    }
}
