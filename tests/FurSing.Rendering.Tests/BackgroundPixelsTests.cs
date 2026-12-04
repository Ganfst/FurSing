using System.Security.Cryptography;
using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

public sealed class BackgroundPixelsTests : IDisposable
{
    private const int W = 200;
    private const int H = 100;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fursing-fondo-" + Guid.NewGuid().ToString("N"));

    public BackgroundPixelsTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
            // Mejor esfuerzo.
        }
    }

    private static SKImage Solid(byte r, byte g, byte b) => MakeImage([[new SKColor(r, g, b)]]);

    private string WritePng(string name, byte r, byte g, byte b)
    {
        using var image = Solid(r, g, b);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static SKBitmap Render(
        IBackgroundSource? source, KaraokeStyle style, int timeMs, Func<int, float>? level = null, IReadOnlyList<LyricLine>? lines = null)
    {
        var bitmap = new SKBitmap(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new KaraokeRenderer { BackgroundSource = source, AudioLevel = level };
        renderer.Draw(canvas, W, H, lines ?? [], style, timeMs);
        return bitmap;
    }

    private static string Hash(SKBitmap bitmap) => Convert.ToHexString(SHA256.HashData(bitmap.Bytes));

    private sealed class FakeSource(bool result) : IBackgroundSource
    {
        public List<int> Times { get; } = [];

        public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
        {
            Times.Add(timeMs);
            return result;
        }

        public void Dispose()
        {
        }
    }

    [Fact]
    public void A_source_with_nothing_to_draw_leaves_the_gradient()
    {
        var fake = new FakeSource(false);
        using var plain = Render(null, new KaraokeStyle(), 0);
        using var withSource = Render(fake, new KaraokeStyle(), 1234);

        Assert.Equal(Hash(plain), Hash(withSource));
        Assert.Equal([1234], fake.Times);
    }

    [Fact]
    public void The_Background_shortcut_wraps_the_image_in_a_source()
    {
        using var image = Solid(10, 20, 30);
        using var renderer = new KaraokeRenderer { Background = image };

        Assert.IsType<ImageBackgroundSource>(renderer.BackgroundSource);
        Assert.Same(image, renderer.Background);

        renderer.Background = null;
        Assert.Null(renderer.BackgroundSource);
    }

    [Fact]
    public void Slideshow_frame_in_the_middle_of_a_cross_fade_lies_between_the_two_images()
    {
        using var source = new SlideshowBackgroundSource([WritePng("a.png", 200, 0, 0), WritePng("b.png", 0, 0, 200)], 4, 1000);
        var style = new KaraokeStyle();

        using var before = Render(source, style, 1000);
        using var during = Render(source, style, 3500);
        using var after = Render(source, style, 4200);

        var a = before.GetPixel(100, 50);
        var mid = during.GetPixel(100, 50);
        var b = after.GetPixel(100, 50);
        Assert.True(IsNear(a, 200, 0, 0));
        Assert.True(IsNear(b, 0, 0, 200));
        Assert.True(IsNear(mid, 100, 0, 100, 3), $"{mid}");
    }

    [Fact]
    public void Slideshow_cut_changes_images_without_a_blend()
    {
        using var source = new SlideshowBackgroundSource([WritePng("a.png", 200, 0, 0), WritePng("b.png", 0, 0, 200)], 4, 0);
        var style = new KaraokeStyle();

        using var last = Render(source, style, 3999);
        using var first = Render(source, style, 4000);

        Assert.True(IsNear(last.GetPixel(10, 10), 200, 0, 0));
        Assert.True(IsNear(first.GetPixel(10, 10), 0, 0, 200));
    }

    [Fact]
    public void Slideshow_skips_images_that_cannot_be_loaded()
    {
        var broken = Path.Combine(_dir, "roto.png");
        File.WriteAllText(broken, "no soy una imagen");
        using var source = new SlideshowBackgroundSource([Path.Combine(_dir, "falta.png"), broken, WritePng("a.png", 0, 200, 0)], 4, 800);

        using var frame = Render(source, new KaraokeStyle(), 5000);

        Assert.True(IsNear(frame.GetPixel(100, 50), 0, 200, 0));
    }

    [Fact]
    public void Slideshow_with_no_usable_image_draws_the_gradient()
    {
        using var source = new SlideshowBackgroundSource([Path.Combine(_dir, "falta.png"), ""], 4, 800);

        using var plain = Render(null, new KaraokeStyle(), 0);
        using var frame = Render(source, new KaraokeStyle(), 0);

        Assert.Equal(Hash(plain), Hash(frame));
    }

    [Fact]
    public void Slideshow_with_one_usable_image_behaves_like_the_image_mode()
    {
        using var single = new SlideshowBackgroundSource([WritePng("a.png", 90, 80, 70)], 2, 3000);
        using var image = Solid(90, 80, 70);
        using var imageSource = new ImageBackgroundSource(image);

        using var fromSlideshow = Render(single, new KaraokeStyle(), 1900);
        using var fromImage = Render(imageSource, new KaraokeStyle(), 1900);

        Assert.Equal(Hash(fromImage), Hash(fromSlideshow));
    }

    [Fact]
    public void Slideshow_keeps_only_the_images_it_needs()
    {
        var paths = Enumerable.Range(0, 5).Select(i => WritePng($"{i}.png", (byte)(i * 40), 0, 0)).ToArray();
        using var source = new SlideshowBackgroundSource(paths, 2, 500);
        var style = new KaraokeStyle();

        for (var slot = 0; slot < 5; slot++)
        {
            using var frame = Render(source, style, slot * 2000);
            Assert.True(IsNear(frame.GetPixel(5, 5), slot * 40, 0, 0));

            // Las que ya no hacen falta se pueden borrar: no se vuelven a leer.
            if (slot >= 1)
                File.Delete(paths[slot - 1]);
        }
    }

    [Theory]
    [InlineData(0, 200)]
    [InlineData(40, 120)]
    [InlineData(80, 40)]
    public void Dim_darkens_the_background_by_its_percentage(double dim, int expected)
    {
        using var image = Solid(200, 200, 200);
        using var source = new ImageBackgroundSource(image);

        using var frame = Render(source, new KaraokeStyle { BackgroundDim = dim }, 0);

        Assert.True(IsNear(frame.GetPixel(100, 50), expected, expected, expected, 2), $"{frame.GetPixel(100, 50)}");
    }

    [Fact]
    public void Dim_also_darkens_the_gradient()
    {
        using var plain = Render(null, new KaraokeStyle(), 0);
        using var dimmed = Render(null, new KaraokeStyle { BackgroundDim = 50 }, 0);

        var before = plain.GetPixel(100, 50);
        var after = dimmed.GetPixel(100, 50);
        Assert.InRange(after.Blue, before.Blue / 2 - 2, before.Blue / 2 + 2);
    }

    private static SKImage BorderedImage()
    {
        using var bitmap = new SKBitmap(200, 100);
        bitmap.Erase(new SKColor(100, 100, 100));
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 200; x++)
            {
                if (x < 4 || x >= 196)
                    bitmap.SetPixel(x, y, SKColors.White);
            }
        }

        return SKImage.FromBitmap(bitmap);
    }

    [Fact]
    public void Reactive_at_level_zero_or_without_a_function_or_without_strength_is_identical_to_not_reactive()
    {
        using var image = BorderedImage();
        using var source = new ImageBackgroundSource(image);
        using var plain = Render(source, new KaraokeStyle(), 500);

        using var zero = Render(source, new KaraokeStyle { BackgroundReactive = true }, 500, _ => 0f);
        using var noFunction = Render(source, new KaraokeStyle { BackgroundReactive = true }, 500, null);
        using var noStrength = Render(source, new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 0 }, 500, _ => 1f);
        using var notReactive = Render(source, new KaraokeStyle { BackgroundReactive = false }, 500, _ => 1f);

        Assert.Equal(Hash(plain), Hash(zero));
        Assert.Equal(Hash(plain), Hash(noFunction));
        Assert.Equal(Hash(plain), Hash(noStrength));
        Assert.Equal(Hash(plain), Hash(notReactive));
    }

    [Fact]
    public void Reactive_at_full_level_brightens_and_scales_the_background_about_its_centre()
    {
        using var image = BorderedImage();
        using var source = new ImageBackgroundSource(image);
        var reactive = new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 100 };

        using var plain = Render(source, new KaraokeStyle(), 500);
        using var full = Render(source, reactive, 500, _ => 1f);

        // El centro se aclara un 15 % hacia el blanco: 100 + 0,15 × 155 = 123.
        Assert.True(IsNear(full.GetPixel(100, 50), 123, 123, 123, 2), $"{full.GetPixel(100, 50)}");
        Assert.True(IsNear(plain.GetPixel(100, 50), 100, 100, 100, 1));

        // Con el 6 % de aumento el borde blanco de 4 px sale del cuadro: en x = 1 se ve gris aclarado, no blanco.
        Assert.True(IsNear(plain.GetPixel(1, 50), 255, 255, 255, 1));
        Assert.True(IsNear(full.GetPixel(1, 50), 123, 123, 123, 3), $"{full.GetPixel(1, 50)}");
    }

    [Fact]
    public void Reactive_half_strength_and_half_level_moves_a_quarter_as_much()
    {
        using var image = BorderedImage();
        using var source = new ImageBackgroundSource(image);

        using var frame = Render(source, new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 50 }, 0, _ => 0.5f);

        // 0,15 × 0,25 × 155 = 5,8 por encima de 100.
        Assert.True(IsNear(frame.GetPixel(100, 50), 106, 106, 106, 2), $"{frame.GetPixel(100, 50)}");
    }

    [Fact]
    public void Reactive_asks_for_the_level_at_the_frame_time_and_clamps_it()
    {
        using var image = Solid(100, 100, 100);
        using var source = new ImageBackgroundSource(image);
        var asked = new List<int>();

        using var frame = Render(
            source,
            new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 100 },
            7777,
            t =>
            {
                asked.Add(t);
                return 9f;
            });

        Assert.Equal([7777], asked);
        Assert.True(IsNear(frame.GetPixel(100, 50), 123, 123, 123, 2));
    }

    [Fact]
    public void The_text_is_never_scaled_or_brightened_by_the_reactive_background()
    {
        // Sin los tipos de letra de Windows el texto cambia de forma pero esta comparación sigue valiendo: es la misma letra en ambos cuadros.
        using var image = Solid(30, 30, 30);
        using var source = new ImageBackgroundSource(image);
        var song = SongE1();

        using var plain = Render(source, new KaraokeStyle(), 9000, null, song);
        using var reactive = Render(source, new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 100 }, 9000, _ => 1f, song);

        var plainBounds = Bounds(plain, IsWhite);
        var reactiveBounds = Bounds(reactive, IsWhite);
        Assert.NotNull(plainBounds);
        Assert.Equal(plainBounds, reactiveBounds);

        var count = (SKBitmap bitmap) => Enumerable.Range(0, H).Sum(y => Enumerable.Range(0, W).Count(x => IsWhite(bitmap.GetPixel(x, y))));
        Assert.Equal(count(plain), count(reactive));
    }

    [Fact]
    public void Dim_and_a_source_apply_in_the_title_card_overload_too()
    {
        using var image = Solid(200, 200, 200);
        using var source = new ImageBackgroundSource(image);
        var project = new KaraokeProject { Style = { BackgroundDim = 40 } };
        project.TitleCard.Enabled = false;

        using var bitmap = new SKBitmap(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new KaraokeRenderer { BackgroundSource = source };
        renderer.Draw(canvas, W, H, project, 0);

        Assert.True(IsNear(bitmap.GetPixel(100, 50), 120, 120, 120, 2));
    }

    [Fact]
    public void FrameRenderer_forwards_the_source_and_the_level_function()
    {
        using var image = Solid(100, 100, 100);
        using var source = new ImageBackgroundSource(image);
        using var renderer = new FrameRenderer(W, H) { BackgroundSource = source, AudioLevel = _ => 1f };
        var style = new KaraokeStyle { BackgroundReactive = true, ReactiveStrength = 100 };
        var bytes = new byte[renderer.FrameBytes];

        renderer.Render([], style, 0, bytes);

        // BGRA: el centro del cuadro es gris aclarado.
        var offset = (50 * W + 100) * 4;
        Assert.InRange(bytes[offset], 121, 125);
    }

    [Fact]
    public void BackgroundSources_creates_the_source_of_the_mode_or_none()
    {
        var a = WritePng("a.png", 1, 2, 3);

        Assert.Null(BackgroundSources.Create(new KaraokeStyle()));
        Assert.Null(BackgroundSources.Create(new KaraokeStyle { BackgroundMode = BackgroundMode.Video, BackgroundVideo = "x.mp4" }));
        Assert.Null(BackgroundSources.Create(new KaraokeStyle { BackgroundMode = BackgroundMode.Image, Background = Path.Combine(_dir, "falta.png") }));
        Assert.Null(BackgroundSources.Create(new KaraokeStyle { BackgroundMode = BackgroundMode.Slideshow }));

        using var image = BackgroundSources.Create(new KaraokeStyle { BackgroundMode = BackgroundMode.Image, Background = a });
        using var slideshow = BackgroundSources.Create(new KaraokeStyle { BackgroundMode = BackgroundMode.Slideshow, BackgroundImages = [a] });
        Assert.IsType<ImageBackgroundSource>(image);
        Assert.IsType<SlideshowBackgroundSource>(slideshow);
    }
}
