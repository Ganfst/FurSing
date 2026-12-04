using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>
/// Cada opción de texto se dibuja de verdad. Solo se afirman propiedades que valen con cualquier fuente: dónde hay
/// color, qué cuadro cambia y cuánto ocupa el texto.
/// </summary>
public class TextStylePixelTests
{
    private const int W = 640;
    private const int H = 360;

    // La página se ve desde el principio; en 500 ms ninguna palabra ha empezado a cantarse.
    private const int Before = 500;

    private static List<LyricLine> One(string text) => [Line(true, Word(text, 1000, 2000))];

    private static List<LyricLine> Two() => [Line(true, Word("Hola", 1000, 2000), Word("luz", 2000, 3000))];

    private static KaraokeStyle Style() => new() { FontSize = 120, LinesToDisplay = 1 };

    private static SKBitmap Frame(List<LyricLine> lines, KaraokeStyle style, int timeMs = Before) =>
        RenderFrame(W, H, lines, style, timeMs);

    private static bool IsGreenish(SKColor c) => c.Green > 150 && c.Red < 100 && c.Blue < 100;

    private static bool IsTextWhite(SKColor c) => c.Red > 200 && c.Green > 200 && c.Blue > 200;

    private static int Width((int Left, int Top, int Right, int Bottom)? b) => b is { } v ? v.Right - v.Left : -1;

    private static int Count(SKBitmap bitmap, Func<SKColor, bool> predicate)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (predicate(bitmap.GetPixel(x, y)))
                    count++;
            }
        }

        return count;
    }

    [Fact]
    public void Outline_color_is_drawn_and_width_zero_draws_none()
    {
        var red = new RgbColor(255, 0, 0);

        using var outlined = Frame(One("Hola"), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, OutlineColor = red, OutlineOpacity = 100 });
        using var bare = Frame(One("Hola"), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, OutlineColor = red, OutlineOpacity = 100, OutlineWidth = 0 });
        using var invisible = Frame(One("Hola"), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, OutlineColor = red, OutlineOpacity = 0 });

        Assert.NotNull(Bounds(outlined, IsRed));
        Assert.Null(Bounds(bare, IsRed));
        Assert.Null(Bounds(invisible, IsRed));
        Assert.NotNull(Bounds(bare, IsTextWhite));
    }

    [Fact]
    public void A_wider_outline_covers_more_pixels()
    {
        var red = new RgbColor(255, 0, 0);

        using var thin = Frame(One("Hola"), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, OutlineColor = red, OutlineOpacity = 100, OutlineWidth = 4 });
        using var thick = Frame(One("Hola"), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, OutlineColor = red, OutlineOpacity = 100, OutlineWidth = 20 });

        Assert.True(Count(thick, IsRed) > Count(thin, IsRed));
    }

    [Fact]
    public void Italic_and_bold_change_the_frame()
    {
        var lines = One("Hola");
        using var normal = Frame(lines, Style());
        using var italic = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, Italic = true });
        using var light = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, Bold = false });

        Assert.False(normal.Bytes.AsSpan().SequenceEqual(italic.Bytes));
        Assert.False(normal.Bytes.AsSpan().SequenceEqual(light.Bytes));
        Assert.False(light.Bytes.AsSpan().SequenceEqual(italic.Bytes));
    }

    [Fact]
    public void Letter_spacing_widens_and_a_negative_one_narrows_the_text()
    {
        var lines = One("Hola");
        using var normal = Frame(lines, Style());
        using var wide = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, LetterSpacing = 15 });
        using var tight = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, LetterSpacing = -5 });

        var normalWidth = Width(Bounds(normal, IsTextWhite));
        Assert.True(Width(Bounds(wide, IsTextWhite)) > normalWidth);
        Assert.True(Width(Bounds(tight, IsTextWhite)) < normalWidth);
    }

    [Fact]
    public void Zero_letter_spacing_is_the_plain_path()
    {
        var lines = One("Hola");
        using var plain = Frame(lines, Style());
        using var zero = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, LetterSpacing = 0 });

        Assert.True(plain.Bytes.AsSpan().SequenceEqual(zero.Bytes));
    }

    [Fact]
    public void Word_spacing_widens_the_gap_between_words()
    {
        using var normal = Frame(Two(), Style());
        using var wide = Frame(Two(), new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, WordSpacing = 200 });

        Assert.True(Width(Bounds(wide, IsTextWhite)) > Width(Bounds(normal, IsTextWhite)));
    }

    [Fact]
    public void Upper_case_draws_the_capitals_without_touching_the_lyrics()
    {
        var typed = One("hola luz");
        using var lower = Frame(typed, Style());
        using var upper = Frame(typed, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, TextCase = TextCase.Upper });
        using var capitals = Frame(One("HOLA LUZ"), Style());

        Assert.False(lower.Bytes.AsSpan().SequenceEqual(upper.Bytes));
        Assert.True(upper.Bytes.AsSpan().SequenceEqual(capitals.Bytes));
        Assert.Equal("hola luz", typed[0].Words[0].Text);
    }

    [Fact]
    public void Shadow_appears_only_with_an_offset_and_follows_its_color()
    {
        var shadow = new RgbColor(0, 255, 0);
        KaraokeStyle With(double offset, double blur = 0, double opacity = 100) => new()
        {
            FontSize = 120, LinesToDisplay = 1, ShadowColor = shadow, ShadowOffset = offset, ShadowBlur = blur, ShadowOpacity = opacity,
        };

        using var none = Frame(One("Hola"), With(0));
        using var sharp = Frame(One("Hola"), With(15));
        using var invisible = Frame(One("Hola"), With(15, opacity: 0));

        Assert.Null(Bounds(none, IsGreenish));
        Assert.NotNull(Bounds(sharp, IsGreenish));
        Assert.True(none.Bytes.AsSpan().SequenceEqual(invisible.Bytes));
    }

    [Fact]
    public void Shadow_goes_down_and_to_the_right_of_the_text()
    {
        var style = new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, ShadowColor = new RgbColor(0, 255, 0), ShadowOffset = 15, OutlineWidth = 0 };

        using var bitmap = Frame(One("Hola"), style);

        var text = Bounds(bitmap, IsTextWhite)!.Value;
        var shadow = Bounds(bitmap, IsGreenish)!.Value;
        Assert.True(shadow.Right > text.Right);
        Assert.True(shadow.Bottom > text.Bottom);
    }

    [Fact]
    public void A_blurred_shadow_spreads_over_more_pixels()
    {
        bool ShadowIsh(SKColor c) => c.Green > c.Blue + 10;
        KaraokeStyle With(double blur) => new()
        {
            FontSize = 120, LinesToDisplay = 1, ShadowColor = new RgbColor(0, 255, 0), ShadowOffset = 10, ShadowBlur = blur, ShadowOpacity = 100,
        };

        using var sharp = Frame(One("Hola"), With(0));
        using var blurred = Frame(One("Hola"), With(20));

        Assert.True(Count(blurred, ShadowIsh) > Count(sharp, ShadowIsh));
    }

    [Fact]
    public void Vertical_position_moves_the_text_from_top_to_bottom()
    {
        var lines = One("Hola");
        KaraokeStyle At(VerticalPosition position) =>
            new() { FontSize = 120, LinesToDisplay = 1, VerticalPosition = position, VerticalMargin = 6 };

        using var top = Frame(lines, At(VerticalPosition.Top));
        using var middle = Frame(lines, At(VerticalPosition.Middle));
        using var bottom = Frame(lines, At(VerticalPosition.Bottom));

        var topBounds = Bounds(top, IsTextWhite)!.Value;
        var middleBounds = Bounds(middle, IsTextWhite)!.Value;
        var bottomBounds = Bounds(bottom, IsTextWhite)!.Value;
        Assert.True(topBounds.Top < middleBounds.Top);
        Assert.True(middleBounds.Top < bottomBounds.Top);
        Assert.True(topBounds.Top >= 0);
        Assert.True(bottomBounds.Bottom < H);
    }

    [Fact]
    public void Top_text_sits_near_the_margin_and_bottom_text_near_the_other_edge()
    {
        var lines = One("Hola");
        using var top = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, VerticalPosition = VerticalPosition.Top, VerticalMargin = 10 });
        using var bottom = Frame(lines, new KaraokeStyle { FontSize = 120, LinesToDisplay = 1, VerticalPosition = VerticalPosition.Bottom, VerticalMargin = 10 });

        Assert.True(Bounds(top, IsTextWhite)!.Value.Top >= H * 0.10 - 2);
        Assert.True(Bounds(bottom, IsTextWhite)!.Value.Bottom <= H * 0.90 + 2);
    }

    [Fact]
    public void Italic_without_a_slanted_face_still_leans()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Italic, [], (_, _) => null);

        // Con o sin cursiva propia de la familia, la fuente pedida en cursiva termina inclinada.
        var font = set.GetFont(0, 100f);
        Assert.True(SKTypeface.Default.FontSlant != SKFontStyleSlant.Upright || font.SkewX < 0);
    }
}
