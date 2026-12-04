using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Reglas R1-R5 sobre superficies pequeñas.</summary>
public class KaraokeRendererTests
{
    private static readonly KaraokeStyle PureStyle = new()
    {
        TextColor = new RgbColor(255, 255, 255),
        HighlightColor = new RgbColor(255, 0, 0),
        FontSize = 120,
        LinesToDisplay = 1,
    };

    [Fact]
    public void R1_default_background_is_an_opaque_vertical_gradient()
    {
        using var bitmap = RenderFrame(320, 180, [], new KaraokeStyle(), 0);

        Assert.True(IsNear(bitmap.GetPixel(10, 0), 0x1F, 0x11, 0x47));
        Assert.True(IsNear(bitmap.GetPixel(300, 179), 0x0A, 0x25, 0x40));
        Assert.Equal(bitmap.GetPixel(10, 90), bitmap.GetPixel(300, 90));      // vertical: no varía en horizontal
        var middle = bitmap.GetPixel(10, 90);
        Assert.InRange(middle.Red, 0x0A, 0x1F);
        Assert.InRange(middle.Blue, 0x40, 0x47);

        for (var y = 0; y < 180; y += 17)
            Assert.Equal(255, bitmap.GetPixel(5, y).Alpha);
    }

    [Fact]
    public void R1_wide_image_covers_the_frame_and_crops_the_sides()
    {
        // 4×2: rojo | verde | azul | amarillo. En un cuadro cuadrado solo caben las dos columnas centrales.
        using var image = MakeImage(
        [
            [SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow],
            [SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow],
        ]);

        using var bitmap = RenderFrame(100, 100, [], new KaraokeStyle(), 0, image);

        // Las columnas visibles son la 1 y la 2 de la imagen; sus centros caen en x = 25 y x = 75.
        Assert.True(IsNear(bitmap.GetPixel(25, 50), 0, 255, 0));
        Assert.True(IsNear(bitmap.GetPixel(75, 50), 0, 0, 255));
        Assert.True(IsNear(bitmap.GetPixel(25, 5), 0, 255, 0));
        Assert.True(IsNear(bitmap.GetPixel(75, 95), 0, 0, 255));
        Assert.Null(Bounds(bitmap, c => c.Red > 200 && c.Green < 60));       // sin rojo
        Assert.Null(Bounds(bitmap, c => c.Red > 200 && c.Green > 200));      // sin amarillo
    }

    [Fact]
    public void R1_tall_image_covers_the_frame_and_crops_top_and_bottom()
    {
        using var image = MakeImage(
        [
            [SKColors.Red, SKColors.Red],
            [SKColors.Lime, SKColors.Lime],
            [SKColors.Blue, SKColors.Blue],
            [SKColors.Yellow, SKColors.Yellow],
        ]);

        using var bitmap = RenderFrame(100, 100, [], new KaraokeStyle(), 0, image);

        // Las filas visibles son la 1 y la 2 de la imagen; sus centros caen en y = 25 e y = 75.
        Assert.True(IsNear(bitmap.GetPixel(50, 25), 0, 255, 0));
        Assert.True(IsNear(bitmap.GetPixel(50, 75), 0, 0, 255));
        Assert.Null(Bounds(bitmap, c => c.Red > 200 && c.Green < 60));
    }

    [Fact]
    public void R4_with_no_visible_page_only_the_background_is_drawn()
    {
        using var empty = RenderFrame(320, 180, [], PureStyle, 0);
        using var silent = RenderFrame(320, 180, SongE1(), PureStyle, 16000);   // entre páginas
        using var before = RenderFrame(320, 180, SongE1(), PureStyle, 100);

        Assert.True(empty.Bytes.AsSpan().SequenceEqual(silent.Bytes));
        Assert.True(empty.Bytes.AsSpan().SequenceEqual(before.Bytes));
    }

    [Fact]
    public void R2_a_visible_page_draws_text_in_the_base_color_with_a_dark_outline()
    {
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };

        using var bitmap = RenderFrame(640, 360, lines, PureStyle, 9000);   // antes de cantar: sin resaltado

        var text = Bounds(bitmap, IsWhite);
        Assert.NotNull(text);
        Assert.Null(Bounds(bitmap, IsRed));
        var (left, top, right, bottom) = text.Value;
        Assert.InRange((left + right) / 2.0, 300, 340);      // centrado en horizontal
        Assert.InRange((top + bottom) / 2.0, 150, 210);      // y en vertical
        // El contorno es más oscuro que el fondo: hay píxeles negros pegados al texto.
        // El fondo más oscuro tiene azul 0x40; con el contorno al 80 % de negro queda por debajo de 20.
        Assert.NotNull(Bounds(bitmap, c => c.Red < 10 && c.Green < 10 && c.Blue < 20));
    }

    [Fact]
    public void R2_text_uses_the_style_color()
    {
        var style = new KaraokeStyle
        {
            TextColor = new RgbColor(0, 255, 0),
            HighlightColor = new RgbColor(255, 0, 0),
            FontSize = 120,
            LinesToDisplay = 1,
        };
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };

        using var bitmap = RenderFrame(640, 360, lines, style, 9000);

        Assert.NotNull(Bounds(bitmap, c => c.Green > 220 && c.Red < 40 && c.Blue < 40));
        Assert.Null(Bounds(bitmap, IsWhite));
    }

    [Fact]
    public void R3_highlight_covers_only_the_sung_side_at_half_progress()
    {
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };

        using var bitmap = RenderFrame(640, 360, lines, PureStyle, 11000);

        var red = Bounds(bitmap, IsRed);
        var white = Bounds(bitmap, IsWhite);
        Assert.NotNull(red);
        Assert.NotNull(white);
        // La palabra está centrada: el 50 % llega justo a la mitad del cuadro.
        Assert.InRange(red.Value.Right, 280, 322);
        Assert.InRange(white.Value.Left, 318, 360);
        Assert.True(red.Value.Left < 320 - 30);
        Assert.True(white.Value.Right > 320 + 30);
    }

    [Fact]
    public void R3_sung_words_stay_highlighted_and_unsynced_words_never_are()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("HHH", 10000, 10500), Word("III", 10500, 11000), Word("LLL")),
        };

        using var after = RenderFrame(640, 360, lines, PureStyle, 10800);

        // III va a medias; HHH está cantada del todo; LLL no tiene tiempos.
        using var done = RenderFrame(640, 360, lines, PureStyle, 11100);
        var red = Bounds(done, IsRed);
        var white = Bounds(done, IsWhite);
        Assert.NotNull(red);
        Assert.NotNull(white);
        Assert.True(red.Value.Right < white.Value.Left + 4);   // todo lo rojo queda a la izquierda de lo blanco
        Assert.NotNull(Bounds(after, IsRed));
        Assert.NotNull(Bounds(after, IsWhite));

        // Con la palabra sin sincronizar sola, nunca hay rojo.
        var plain = new List<LyricLine> { Line(true, Word("HHH", 10000, 10500), Word("LLL")) };
        using var plainFrame = RenderFrame(640, 360, plain, PureStyle, 10600);
        var plainRed = Bounds(plainFrame, IsRed);
        var plainWhite = Bounds(plainFrame, IsWhite);
        Assert.NotNull(plainRed);
        Assert.NotNull(plainWhite);
        Assert.True(plainRed.Value.Right < plainWhite.Value.Left + 4);
        Assert.True(plainWhite.Value.Right > 320);   // LLL (a la derecha) sigue en el color base
    }

    [Fact]
    public void R5_style_values_are_clamped_without_modifying_the_object()
    {
        var wild = new KaraokeStyle
        {
            TextColor = new RgbColor(255, 255, 255),
            HighlightColor = new RgbColor(255, 0, 0),
            FontSize = 5000,
            LineSpacing = 99,
            LinesToDisplay = 50,
        };
        var clamped = new KaraokeStyle
        {
            TextColor = wild.TextColor,
            HighlightColor = wild.HighlightColor,
            FontSize = StyleLimits.MaxFontSize,
            LineSpacing = StyleLimits.MaxLineSpacing,
            LinesToDisplay = StyleLimits.MaxLinesToDisplay,
        };
        var lines = SongE1();

        using var a = RenderFrame(320, 180, lines, wild, 10100);
        using var b = RenderFrame(320, 180, lines, clamped, 10100);

        Assert.True(a.Bytes.AsSpan().SequenceEqual(b.Bytes));
        Assert.Equal(5000, wild.FontSize);
        Assert.Equal(99, wild.LineSpacing);
        Assert.Equal(50, wild.LinesToDisplay);
    }

    [Fact]
    public void A_missing_font_family_falls_back_instead_of_failing()
    {
        var style = new KaraokeStyle
        {
            FontFamily = "No existe esta fuente 12345",
            TextColor = new RgbColor(255, 255, 255),
            FontSize = 120,
            LinesToDisplay = 1,
        };
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };

        using var bitmap = RenderFrame(640, 360, lines, style, 9000);

        Assert.NotNull(Bounds(bitmap, IsWhite));
    }

    [Fact]
    public void A_720_frame_is_the_1080_frame_scaled()
    {
        var lines = new List<LyricLine> { Line(true, Word("HOLA", 10000, 12000), Word("MUNDO", 12000, 14000)) };
        var style = new KaraokeStyle
        {
            TextColor = new RgbColor(255, 255, 255),
            HighlightColor = new RgbColor(255, 0, 0),
            LinesToDisplay = 1,
        };

        using var big = RenderFrame(1920, 1080, lines, style, 9000);
        using var small = RenderFrame(1280, 720, lines, style, 9000);

        var bigBox = Bounds(big, IsWhite);
        var smallBox = Bounds(small, IsWhite);
        Assert.NotNull(bigBox);
        Assert.NotNull(smallBox);
        const double ratio = 1280 / 1920.0;
        Assert.InRange(smallBox.Value.Left, bigBox.Value.Left * ratio - 4, bigBox.Value.Left * ratio + 4);
        Assert.InRange(smallBox.Value.Right, bigBox.Value.Right * ratio - 4, bigBox.Value.Right * ratio + 4);
        Assert.InRange(smallBox.Value.Top, bigBox.Value.Top * ratio - 4, bigBox.Value.Top * ratio + 4);
        Assert.InRange(smallBox.Value.Bottom, bigBox.Value.Bottom * ratio - 4, bigBox.Value.Bottom * ratio + 4);
    }

    [Fact]
    public void Left_alignment_puts_the_text_at_the_left_margin()
    {
        var style = new KaraokeStyle
        {
            TextColor = new RgbColor(255, 255, 255),
            Alignment = LyricsAlignment.Left,
            FontSize = 120,
            LinesToDisplay = 1,
        };
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };

        using var bitmap = RenderFrame(640, 360, lines, style, 9000);

        var box = Bounds(bitmap, IsWhite);
        Assert.NotNull(box);
        Assert.InRange(box.Value.Left, 38, 60);   // 6 % de 640 = 38,4 más el espacio propio de la letra
    }
}
