using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Disposición de bytes de <see cref="FrameRenderer"/> y utilidades del dibujo.</summary>
public class FrameRendererTests
{
    [Fact]
    public void Frame_size_is_width_times_height_times_four()
    {
        using var renderer = new FrameRenderer(32, 18);

        Assert.Equal(32, renderer.Width);
        Assert.Equal(18, renderer.Height);
        Assert.Equal(32 * 18 * 4, renderer.FrameBytes);
    }

    [Fact]
    public void Pixels_are_bgra_with_the_top_row_first()
    {
        // 2×2: arriba (200,100,50), abajo (10,20,30). El cuadro es 8×8: la imagen cubre todo y las esquinas son puras.
        using var image = MakeImage(
        [
            [new SKColor(200, 100, 50), new SKColor(200, 100, 50)],
            [new SKColor(10, 20, 30), new SKColor(10, 20, 30)],
        ]);
        using var renderer = new FrameRenderer(8, 8) { Background = image };
        var buffer = new byte[renderer.FrameBytes];

        renderer.Render([], new KaraokeStyle(), 0, buffer);

        Assert.Equal([50, 100, 200, 255], buffer[..4]);                       // primer píxel: arriba a la izquierda, B G R A
        Assert.Equal([30, 20, 10, 255], buffer[^4..]);                        // último: abajo a la derecha
        Assert.Equal([50, 100, 200, 255], buffer[(7 * 4)..(7 * 4 + 4)]);      // arriba a la derecha
        Assert.Equal([30, 20, 10, 255], buffer[(7 * 8 * 4)..(7 * 8 * 4 + 4)]); // abajo a la izquierda
    }

    [Fact]
    public void Render_matches_the_renderer_on_a_bitmap()
    {
        var style = new KaraokeStyle { FontSize = 120, LinesToDisplay = 1 };
        var lines = new List<LyricLine> { Line(true, Word("HHHH", 10000, 12000)) };
        using var renderer = new FrameRenderer(320, 180);
        var buffer = new byte[renderer.FrameBytes];

        renderer.Render(lines, style, 11000, buffer);

        using var bitmap = RenderFrame(320, 180, lines, style, 11000);
        Assert.True(bitmap.Bytes.AsSpan().SequenceEqual(buffer));
        Assert.NotNull(Bounds(bitmap, IsWhite));
    }

    [Fact]
    public void Render_is_deterministic_and_repeatable_on_the_same_surface()
    {
        var lines = SongE1();
        var style = new KaraokeStyle();
        using var renderer = new FrameRenderer(160, 90);
        var first = new byte[renderer.FrameBytes];
        var other = new byte[renderer.FrameBytes];
        var again = new byte[renderer.FrameBytes];

        renderer.Render(lines, style, 11000, first);
        renderer.Render(lines, style, 100, other);      // un cuadro distinto entre medias
        renderer.Render(lines, style, 11000, again);

        Assert.False(first.AsSpan().SequenceEqual(other));
        Assert.True(first.AsSpan().SequenceEqual(again));
    }

    [Fact]
    public void A_destination_that_is_too_small_is_rejected()
    {
        using var renderer = new FrameRenderer(8, 8);
        var buffer = new byte[renderer.FrameBytes - 1];

        Assert.Throws<ArgumentException>(() => renderer.Render([], new KaraokeStyle(), 0, buffer));
    }

    [Fact]
    public void BackgroundImage_returns_null_for_missing_or_invalid_files_and_loads_a_real_png()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fursing-render-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var text = Path.Combine(dir, "falso.png");
            File.WriteAllText(text, "esto no es una imagen");
            var png = Path.Combine(dir, "real.png");
            using (var image = MakeImage([[SKColors.Red, SKColors.Blue]]))
            using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
                File.WriteAllBytes(png, data.ToArray());

            Assert.Null(BackgroundImage.TryLoad(Path.Combine(dir, "no-existe.png")));
            Assert.Null(BackgroundImage.TryLoad(text));
            Assert.Null(BackgroundImage.TryLoad(dir));
            Assert.Null(BackgroundImage.TryLoad(""));

            using var loaded = BackgroundImage.TryLoad(png);
            Assert.NotNull(loaded);
            Assert.Equal(2, loaded.Width);
            Assert.Equal(1, loaded.Height);
            File.Delete(png);   // el archivo no queda abierto
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FontCatalog_is_sorted_without_duplicates()
    {
        var families = FontCatalog.GetInstalledFamilies();

        Assert.Equal(families.Distinct(StringComparer.Ordinal).Count(), families.Count);
        Assert.Equal(families.Order(StringComparer.CurrentCulture), families);
    }
}
