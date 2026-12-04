using System.Runtime.CompilerServices;
using FurSing.App.Services;
using FurSing.Core.Settings;
using SkiaSharp;

namespace FurSing.App.Tests;

/// <summary>Las seis variantes del icono: un .ico válido con cuatro tamaños y un dibujo propio cada una.</summary>
public sealed class AppIconRendererTests
{
    private static readonly int[] ExpectedSizes = [16, 32, 48, 256];

    private static string ShippedIcon([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(testFile)!, "..", "..", "src", "FurSing.App", "Assets", "FurSing.ico"));

    /// <summary>Lee el ICONDIR: cuántos cuadros hay y de qué tamaño, comprobando que cada entrada cae dentro del archivo.</summary>
    private static List<(int Size, int Length, int Offset)> ReadDirectory(byte[] ico)
    {
        Assert.True(ico.Length > 6);
        Assert.Equal(0, BitConverter.ToUInt16(ico, 0));
        Assert.Equal(1, BitConverter.ToUInt16(ico, 2));

        var count = BitConverter.ToUInt16(ico, 4);
        var entries = new List<(int, int, int)>();
        for (var i = 0; i < count; i++)
        {
            var at = 6 + i * 16;
            var size = ico[at] == 0 ? 256 : ico[at];
            var length = BitConverter.ToInt32(ico, at + 8);
            var offset = BitConverter.ToInt32(ico, at + 12);
            Assert.True(offset >= 6 + count * 16);
            Assert.True(offset + length <= ico.Length);
            entries.Add((size, length, offset));
        }

        return entries;
    }

    private static byte[] Pixels(string id, int px)
    {
        using var bitmap = SKBitmap.Decode(AppIconRenderer.CreatePng(id, px));
        return bitmap.Bytes;
    }

    public static TheoryData<string> OtherVariants => [.. AppIconIds.All.Where(id => id != AppIconIds.Violet)];

    [Theory]
    [MemberData(nameof(OtherVariants))]
    public void Each_drawn_variant_is_an_ico_with_the_four_sizes(string id)
    {
        var ico = AppIconRenderer.CreateIco(id);

        var entries = ReadDirectory(ico);

        Assert.Equal(ExpectedSizes, entries.Select(entry => entry.Size));
        foreach (var (size, length, offset) in entries)
        {
            using var bitmap = SKBitmap.Decode(ico.AsSpan(offset, length));
            Assert.NotNull(bitmap);
            Assert.Equal(size, bitmap.Width);
            Assert.Equal(size, bitmap.Height);
        }
    }

    [Fact]
    public void Violet_is_the_shipped_icon_byte_for_byte()
    {
        Assert.Equal(File.ReadAllBytes(ShippedIcon()), AppIconRenderer.CreateIco(AppIconIds.Violet));
    }

    [Fact]
    public void An_unknown_id_gives_the_violet_icon()
    {
        Assert.Equal(AppIconRenderer.CreateIco(AppIconIds.Violet), AppIconRenderer.CreateIco("rainbow"));
    }

    [Fact]
    public void The_variants_look_different_from_each_other()
    {
        var drawings = AppIconIds.All.Select(id => Convert.ToHexString(Pixels(id, 64))).ToList();

        Assert.Equal(AppIconIds.All.Count, drawings.Distinct().Count());
    }

    [Fact]
    public void Drawing_is_deterministic()
    {
        foreach (var id in AppIconIds.All)
            Assert.Equal(AppIconRenderer.CreatePng(id, 48), AppIconRenderer.CreatePng(id, 48));
    }

    [Fact]
    public void The_tile_has_rounded_transparent_corners_and_a_painted_centre()
    {
        foreach (var id in AppIconIds.All)
        {
            using var bitmap = SKBitmap.Decode(AppIconRenderer.CreatePng(id, 256));

            Assert.Equal(0, bitmap.GetPixel(0, 0).Alpha);
            Assert.Equal(255, bitmap.GetPixel(128, 128).Alpha);
        }
    }

    [Fact]
    public void The_sung_half_of_the_top_bar_uses_the_highlight_colour()
    {
        using var bitmap = SKBitmap.Decode(AppIconRenderer.CreatePng(AppIconIds.Midnight, 256));
        var y = (int)(256 * 0.425);

        var sung = bitmap.GetPixel((int)(256 * 0.30), y);
        var unsung = bitmap.GetPixel((int)(256 * 0.70), y);

        Assert.True(sung.Red > 200 && sung.Green < 100, "la mitad cantada es roja");
        Assert.True(unsung.Red > 200 && unsung.Green > 200 && unsung.Blue > 200, "la otra mitad es blanca");
    }

    [Fact]
    public void A_preview_size_of_zero_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppIconRenderer.CreatePng(AppIconIds.Ember, 0));
    }
}
