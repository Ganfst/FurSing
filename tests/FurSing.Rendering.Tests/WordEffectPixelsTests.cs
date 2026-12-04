using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Los efectos de palabra dibujados: propiedades de los píxeles que valen con cualquier fuente.</summary>
public class WordEffectPixelsTests
{
    private const int W = 640;
    private const int H = 360;

    private static KaraokeStyle StyleOf(WordEffect effect) => new()
    {
        FontSize = 200,
        TextColor = new RgbColor(255, 255, 255),
        HighlightColor = new RgbColor(255, 0, 0),
        LinesToDisplay = 1,
        PageIn = PageTransition.None,
        PageOut = PageTransition.None,
        WordEffect = effect,
    };

    private static SKBitmap Frame(KaraokeStyle style, List<LyricLine> lines, int t) => RenderFrame(W, H, lines, style, t);

    private static List<LyricLine> OneWord(string text = "MMMM") => [Line(true, Word(text, 1000, 3000))];

    private static int Whites(SKBitmap bitmap) => PixelDiff.Count(bitmap, IsWhite);

    private static int Reds(SKBitmap bitmap) => PixelDiff.Count(bitmap, IsRed);

    [Fact]
    public void Wipe_is_the_default_and_fills_part_of_the_word()
    {
        using var half = Frame(StyleOf(WordEffect.Wipe), OneWord(), 2000);
        Assert.True(Whites(half) > 200);
        Assert.True(Reds(half) > 200);
    }

    [Fact]
    public void Instant_has_no_text_colour_left_in_the_word_from_its_start()
    {
        using var before = Frame(StyleOf(WordEffect.Instant), OneWord(), 999);
        using var at = Frame(StyleOf(WordEffect.Instant), OneWord(), 1000);

        Assert.True(Whites(before) > 200);
        Assert.Equal(0, Reds(before));
        Assert.Equal(0, Whites(at));
        Assert.True(Reds(at) > 200);
    }

    [Fact]
    public void Fade_blends_the_two_colours_and_ends_whole()
    {
        using var half = Frame(StyleOf(WordEffect.Fade), OneWord(), 1200);
        using var done = Frame(StyleOf(WordEffect.Fade), OneWord(), 1400);

        var mixed = PixelDiff.Count(half, c => c.Red > 200 && c.Green is > 100 and < 160 && c.Blue is > 100 and < 160);
        Assert.True(mixed > 100);
        Assert.Equal(0, Reds(half));
        Assert.Equal(0, Whites(done));
        Assert.True(Reds(done) > 200);
    }

    [Fact]
    public void Pop_grows_the_word_about_its_own_centre_without_moving_its_neighbour()
    {
        var lines = new List<LyricLine> { Line(true, Word("MM", 1000, 1500), Word("WW", 2000, 3000)) };
        using var peak = Frame(StyleOf(WordEffect.Pop), lines, 1110);
        using var rest = Frame(StyleOf(WordEffect.Pop), lines, 1400);

        var big = PixelDiff.Bounds(peak, IsRed)!.Value;
        var normal = PixelDiff.Bounds(rest, IsRed)!.Value;
        Assert.InRange((big.Right - big.Left) / (double)(normal.Right - normal.Left), 1.12, 1.22);
        Assert.InRange(((big.Left + big.Right) - (normal.Left + normal.Right)) / 2.0, -2, 2);

        // La palabra vecina, que aún no se canta, queda con los mismos píxeles.
        var next = PixelDiff.Bounds(rest, IsWhite)!.Value;
        for (var y = 0; y < H; y++)
        {
            for (var x = next.Left; x <= next.Right; x++)
                Assert.Equal(rest.GetPixel(x, y), peak.GetPixel(x, y));
        }
    }

    [Fact]
    public void Pop_with_letter_spacing_scales_the_measured_width_of_the_word()
    {
        var style = StyleOf(WordEffect.Pop);
        style.LetterSpacing = 20;
        using var peak = Frame(style, OneWord(), 1110);
        using var rest = Frame(style, OneWord(), 1400);

        var big = PixelDiff.Bounds(peak, IsRed)!.Value;
        var normal = PixelDiff.Bounds(rest, IsRed)!.Value;
        Assert.InRange((big.Right - big.Left) / (double)(normal.Right - normal.Left), 1.14, 1.22);
        Assert.InRange(((big.Left + big.Right) - (normal.Left + normal.Right)) / 2.0, -2, 2);
        Assert.InRange(((big.Top + big.Bottom) - (normal.Top + normal.Bottom)) / 2.0, -2, 2);
    }

    [Fact]
    public void Underline_keeps_the_word_in_the_text_colour_and_grows_a_bar_under_it()
    {
        using var half = Frame(StyleOf(WordEffect.Underline), OneWord(), 2000);
        var text = PixelDiff.Bounds(half, IsWhite)!.Value;
        var bar = PixelDiff.Bounds(half, IsRed)!.Value;

        Assert.True(bar.Top >= text.Bottom - 1);
        Assert.InRange(bar.Bottom - bar.Top, 2, 10);
        Assert.InRange((bar.Right - bar.Left) / (double)(text.Right - text.Left), 0.4, 0.6);
        Assert.InRange(bar.Left, text.Left - 8, text.Left + 8);
    }

    [Fact]
    public void Underline_changes_the_word_to_the_highlight_colour_after_its_end_and_the_bar_stays()
    {
        using var after = Frame(StyleOf(WordEffect.Underline), OneWord(), 3300);
        var red = PixelDiff.Bounds(after, IsRed)!.Value;

        Assert.Equal(0, Whites(after));
        Assert.True(red.Bottom - red.Top > 30);
    }

    [Fact]
    public void Underline_with_the_outline_off_draws_the_bar_without_any_dark_edge()
    {
        var style = StyleOf(WordEffect.Underline);
        style.OutlineWidth = 0;
        using var plain = Frame(style, OneWord(), 2000);
        style.OutlineWidth = 8;
        using var outlined = Frame(style, OneWord(), 2000);

        static bool Dark(SKColor c) => c.Red < 20 && c.Green < 20 && c.Blue < 30;
        Assert.True(Reds(plain) > 20);
        Assert.Equal(0, PixelDiff.Count(plain, Dark));
        Assert.True(PixelDiff.Count(outlined, Dark) > 100);
    }

    [Fact]
    public void Upper_case_draws_every_effect_like_the_typed_capitals()
    {
        foreach (var effect in Enum.GetValues<WordEffect>())
        {
            var upper = StyleOf(effect);
            upper.TextCase = TextCase.Upper;
            using var a = Frame(upper, OneWord("abc"), 1100);
            using var b = Frame(StyleOf(effect), OneWord("ABC"), 1100);
            Assert.Equal(b.Bytes, a.Bytes);
        }
    }

    [Theory]
    [InlineData(WordEffect.Instant)]
    [InlineData(WordEffect.Fade)]
    [InlineData(WordEffect.Pop)]
    [InlineData(WordEffect.Underline)]
    public void A_colour_emoji_in_a_word_draws_with_every_effect(WordEffect effect)
    {
        var lines = OneWord("a\U0001F600");
        using var before = Frame(StyleOf(effect), lines, 900);
        using var during = Frame(StyleOf(effect), lines, 1110);
        using var after = Frame(StyleOf(effect), lines, 3500);

        Assert.NotEqual(before.Bytes, during.Bytes);
        if (effect != WordEffect.Instant)
            Assert.NotEqual(during.Bytes, after.Bytes);
    }

    [Fact]
    public void A_word_effect_of_its_own_wins_over_the_project_effect()
    {
        var own = OneWord();
        own[0].Words[0].Effect = WordEffect.Instant;

        using var overridden = Frame(StyleOf(WordEffect.Wipe), own, 1010);
        using var inherited = Frame(StyleOf(WordEffect.Wipe), OneWord(), 1010);
        Assert.Equal(0, Whites(overridden));
        Assert.True(Whites(inherited) > 200);

        own[0].Words[0].Effect = WordEffect.Wipe;
        using var wipeInInstant = Frame(StyleOf(WordEffect.Instant), own, 2000);
        Assert.True(Whites(wipeInInstant) > 200);
        Assert.True(Reds(wipeInInstant) > 200);
    }

    [Fact]
    public void Three_words_can_each_have_their_own_effect()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("MM", 1000, 2000), Word("MM", 1000, 2000), Word("MM", 1000, 2000)),
        };
        lines[0].Words[0].Effect = WordEffect.Instant;
        lines[0].Words[1].Effect = WordEffect.Wipe;
        lines[0].Words[2].Effect = WordEffect.Underline;

        using var frame = Frame(StyleOf(WordEffect.Fade), lines, 1500);

        // Instantánea y barrido dan rojo; el subrayado conserva el blanco: los tres se ven distintos a la vez.
        Assert.True(Reds(frame) > 200);
        Assert.True(Whites(frame) > 200);
    }
}
