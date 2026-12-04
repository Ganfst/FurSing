using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Dibujo de caracteres que la fuente principal no tiene. Solo afirma lo que vale con cualquier conjunto de fuentes instaladas.</summary>
public class GlyphFallbackRendererTests
{
    private static readonly KaraokeStyle PureStyle = new()
    {
        TextColor = new RgbColor(255, 255, 255),
        HighlightColor = new RgbColor(255, 0, 0),
        FontSize = 120,
        LinesToDisplay = 1,
        PageIn = PageTransition.None,
        PageOut = PageTransition.None,
    };

    private static int CountWhere(SKBitmap bitmap, Func<SKColor, bool> predicate)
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

    private static List<LyricLine> OneWord(string text) => [Line(true, Word(text, 10000, 12000))];

    [Fact]
    public void W2_a_word_with_ideograms_is_placed_with_the_width_of_its_runs()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, []);
        var lines = OneWord("hola漢字");
        var page = LyricPager.BuildPages(lines, 1)[0];

        var layout = FrameLayout.Compute(page, lines, PureStyle, 1280, 720, set.Measure);

        var word = layout.Lines[0].Words[0];
        Assert.Equal(set.Measure("hola漢字", layout.FontSize), word.Width, 0.01);
    }

    [Fact]
    public void W4_the_highlight_wipe_crosses_the_run_boundary()
    {
        var lines = OneWord("ab漢字");
        using var before = RenderFrame(1280, 720, lines, PureStyle, 9000);
        using var half = RenderFrame(1280, 720, lines, PureStyle, 11000);
        using var done = RenderFrame(1280, 720, lines, PureStyle, 12500);

        var whiteBefore = CountWhere(before, IsWhite);
        Assert.True(whiteBefore > 0);
        Assert.Null(Bounds(before, IsRed));

        var red = Bounds(half, IsRed);
        var white = Bounds(half, IsWhite);
        Assert.NotNull(red);
        Assert.NotNull(white);
        Assert.True(red.Value.Right < white.Value.Left + 4);

        // Cantada del todo, lo blanco que queda son bordes suavizados de otros píxeles.
        Assert.True(CountWhere(done, IsWhite) < whiteBefore / 50);
        Assert.NotNull(Bounds(done, IsRed));
    }

    [Fact]
    public void W6_a_character_no_font_has_is_measured_and_drawn()
    {
        var lines = OneWord("\U0010FFFD");
        using var empty = RenderFrame(640, 360, [], PureStyle, 9000);
        using var frame = RenderFrame(640, 360, lines, PureStyle, 9000);
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, []);

        Assert.True(set.Measure("\U0010FFFD", 120f) > 0);
        Assert.False(empty.Bytes.AsSpan().SequenceEqual(frame.Bytes));
    }

    [Fact]
    public void A_colour_emoji_keeps_its_own_colours_without_outline_or_highlight_change()
    {
        var lines = OneWord("\U0001F600");
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, []);
        using var empty = RenderFrame(640, 360, [], PureStyle, 9000);
        using var before = RenderFrame(640, 360, lines, PureStyle, 9000);
        using var half = RenderFrame(640, 360, lines, PureStyle, 11000);
        using var done = RenderFrame(640, 360, lines, PureStyle, 12500);

        // Se dibuja en cualquier caso, con el emoji o con el cuadro de la fuente principal.
        Assert.False(empty.Bytes.AsSpan().SequenceEqual(before.Bytes));

        var face = set.FaceOf(0x1F600);
        if (face <= 0 || !set.IsColorFace(face))
            return;

        Assert.True(before.Bytes.AsSpan().SequenceEqual(half.Bytes));
        Assert.True(before.Bytes.AsSpan().SequenceEqual(done.Bytes));
        Assert.Null(Bounds(done, IsRed));
        // Sin contorno: no hay negro del contorno (el fondo más oscuro tiene azul 0x40).
        Assert.Null(Bounds(before, c => c.Red < 10 && c.Green < 10 && c.Blue < 20));
    }

    [Fact]
    public void C4_nothing_is_looked_up_again_between_frames()
    {
        var calls = 0;
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) =>
        {
            calls++;
            return null;
        });

        for (var frame = 0; frame < 200; frame++)
        {
            set.Measure("hola\U0010FFFD", 40f + frame % 3);
            set.Runs("mundo\U0010FFFC");
        }

        Assert.Equal(2, calls);

        var lines = OneWord("hola漢\U0001F600\U0010FFFD");
        using var renderer = new KaraokeRenderer();
        using var bitmap = new SKBitmap(640, 360);
        using var canvas = new SKCanvas(bitmap);
        for (var time = 9000; time < 12500; time += 20)
            renderer.Draw(canvas, 640, 360, lines, PureStyle, time);
    }

    [Fact]
    public void C3_changing_the_language_hints_keeps_drawing()
    {
        var lines = OneWord("漢字");
        using var renderer = new KaraokeRenderer();
        using var first = new SKBitmap(640, 360);
        using var second = new SKBitmap(640, 360);

        renderer.LanguageHints = ["es"];
        renderer.LanguageHints = ["es"];
        using (var canvas = new SKCanvas(first))
            renderer.Draw(canvas, 640, 360, lines, PureStyle, 9000);
        renderer.LanguageHints = ["es"];
        using (var canvas = new SKCanvas(second))
            renderer.Draw(canvas, 640, 360, lines, PureStyle, 9000);
        Assert.True(first.Bytes.AsSpan().SequenceEqual(second.Bytes));

        renderer.LanguageHints = ["es", "ja"];
        Assert.Equal(["es", "ja"], renderer.LanguageHints);
        using (var canvas = new SKCanvas(second))
            renderer.Draw(canvas, 640, 360, lines, PureStyle, 9000);
        Assert.Throws<ArgumentNullException>(() => renderer.LanguageHints = null!);
    }

    [Fact]
    public void Frame_renderer_forwards_the_language_hints()
    {
        using var renderer = new FrameRenderer(64, 36) { LanguageHints = ["ja"] };

        Assert.Equal(["ja"], renderer.LanguageHints);
    }

    [Fact]
    public void Dispose_releases_the_fallbacks_and_can_be_repeated()
    {
        var renderer = new KaraokeRenderer();
        using (var bitmap = new SKBitmap(320, 180))
        using (var canvas = new SKCanvas(bitmap))
            renderer.Draw(canvas, 320, 180, OneWord("hola漢"), PureStyle, 11000);

        renderer.Dispose();
        renderer.Dispose();
    }
}
