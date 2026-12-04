using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.Contract.ContractKit;

namespace FurSing.Rendering.Tests.Contract;

public class HelpersContractTests
{
    // ---- BackgroundImage.TryLoad ----

    [Fact]
    public void TryLoad_MissingFile_Null()
    {
        Assert.Null(BackgroundImage.TryLoad(TempPath(".png")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("?:<>|*")]
    public void TryLoad_BadPaths_NullNoThrow(string path)
    {
        Assert.Null(BackgroundImage.TryLoad(path));
    }

    [Fact]
    public void TryLoad_Directory_Null()
    {
        Assert.Null(BackgroundImage.TryLoad(Path.GetTempPath()));
    }

    [Fact]
    public void TryLoad_EmptyFile_Null()
    {
        var p = TempPath(".png");
        File.WriteAllBytes(p, []);
        try { Assert.Null(BackgroundImage.TryLoad(p)); }
        finally { File.Delete(p); }
    }

    [Fact]
    public void TryLoad_CorruptPng_Null()
    {
        // Cabecera PNG correcta seguida de basura.
        var p = TempPath(".png");
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5];
        File.WriteAllBytes(p, header);
        try { Assert.Null(BackgroundImage.TryLoad(p)); }
        finally { File.Delete(p); }
    }

    [Fact]
    public void TryLoad_TextFileNamedPng_Null()
    {
        var p = TempPath(".png");
        File.WriteAllText(p, "esto no es una imagen");
        try { Assert.Null(BackgroundImage.TryLoad(p)); }
        finally { File.Delete(p); }
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, ".png")]
    [InlineData(SKEncodedImageFormat.Jpeg, ".jpg")]
    public void TryLoad_ValidImage_LoadsWithRightSize(SKEncodedImageFormat format, string ext)
    {
        var p = TempPath(ext);
        using (var img = Bands(40, 30, true, SKColors.Red, SKColors.Blue))
        using (var data = img.Encode(format, 95))
            File.WriteAllBytes(p, data.ToArray());
        try
        {
            using var loaded = BackgroundImage.TryLoad(p);
            Assert.NotNull(loaded);
            Assert.Equal(40, loaded!.Width);
            Assert.Equal(30, loaded.Height);
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void TryLoad_FileIsNotLockedAfterLoad()
    {
        var p = TempPath(".png");
        using (var img = Bands(8, 8, true, SKColors.Red))
        using (var data = img.Encode(SKEncodedImageFormat.Png, 100))
            File.WriteAllBytes(p, data.ToArray());
        using var loaded = BackgroundImage.TryLoad(p);
        Assert.NotNull(loaded);
        File.Delete(p); // falla si el archivo sigue abierto
        Assert.False(File.Exists(p));
    }

    [Fact]
    public void BackgroundFromFile_RendersLikeInMemoryImage()
    {
        var p = TempPath(".png");
        using var mem = Bands(100, 400, false, SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow);
        using (var data = mem.Encode(SKEncodedImageFormat.Png, 100))
            File.WriteAllBytes(p, data.ToArray());
        try
        {
            using var loaded = BackgroundImage.TryLoad(p);
            using var a = Draw(320, 180, [], new KaraokeStyle(), 0, mem);
            using var b = Draw(320, 180, [], new KaraokeStyle(), 0, loaded);
            Assert.True(Near(b.GetPixel(160, 20), 0, 255, 0, 6));
            Assert.True(Near(b.GetPixel(160, 170), 0, 0, 255, 6));
        }
        finally { File.Delete(p); }
    }

    // ---- FrameRenderer ----

    [Theory]
    [InlineData(320, 180)]
    [InlineData(101, 57)]
    [InlineData(1, 1)]
    [InlineData(7, 3)]
    public void FrameRenderer_SizesAndBytes(int w, int h)
    {
        using var fr = new FrameRenderer(w, h);
        Assert.Equal(w, fr.Width);
        Assert.Equal(h, fr.Height);
        Assert.Equal(w * h * 4, fr.FrameBytes);
    }

    [Fact]
    public void FrameRenderer_ByteOrderIsBgra_TopRowFirst_NoPadding()
    {
        // Fondo plano rojo (255,0,0): bytes B=0, G=0, R=255, A=255 en todos los píxeles.
        using var img = Bands(10, 10, true, SKColors.Red);
        using var fr = new FrameRenderer(101, 57) { Background = img };
        var buf = new byte[fr.FrameBytes];
        fr.Render([], new KaraokeStyle(), 0, buf);
        for (var i = 0; i < buf.Length; i += 4 * 97)
        {
            Assert.True(buf[i] <= 3, "B");
            Assert.True(buf[i + 1] <= 3, "G");
            Assert.True(buf[i + 2] >= 252, "R");
            Assert.Equal(255, buf[i + 3]);
        }
        // Último píxel (esquina inferior derecha) sin relleno por fila.
        var last = buf.Length - 4;
        Assert.True(buf[last + 2] >= 252);
        Assert.Equal(255, buf[last + 3]);
    }

    [Fact]
    public void FrameRenderer_FirstPixelIsTopLeft_LastRowIsBottom()
    {
        // Degradado: primer píxel ~ #1F1147 (BGRA: 47 11 1F FF); primer píxel de la última fila ~ #0A2540 (40 25 0A FF).
        using var fr = new FrameRenderer(64, 36);
        var buf = new byte[fr.FrameBytes];
        fr.Render([], new KaraokeStyle(), 0, buf);
        Assert.InRange(buf[0], 0x47 - 4, 0x47 + 4);
        Assert.InRange(buf[1], 0x11 - 4, 0x11 + 4);
        Assert.InRange(buf[2], 0x1F - 4, 0x1F + 4);
        Assert.Equal(255, buf[3]);
        var o = 35 * 64 * 4;
        Assert.InRange(buf[o], 0x40 - 4, 0x40 + 4);
        Assert.InRange(buf[o + 1], 0x25 - 4, 0x25 + 4);
        Assert.InRange(buf[o + 2], 0x0A - 4, 0x0A + 4);
    }

    [Fact]
    public void FrameRenderer_TopLeftOfAsymmetricImage_IsTopLeftColour()
    {
        // Imagen 2x2: arriba-izquierda roja, el resto azul (hecha a mano). Con misma proporción: se cubre sin recorte.
        using var bmp = new SKBitmap(2, 2, SKColorType.Rgba8888, SKAlphaType.Premul);
        bmp.SetPixel(0, 0, SKColors.Red);
        bmp.SetPixel(1, 0, SKColors.Blue);
        bmp.SetPixel(0, 1, SKColors.Blue);
        bmp.SetPixel(1, 1, SKColors.Blue);
        using var img = SKImage.FromBitmap(bmp);
        using var fr = new FrameRenderer(64, 64) { Background = img };
        var buf = new byte[fr.FrameBytes];
        fr.Render([], new KaraokeStyle(), 0, buf);
        // Primer píxel: rojo (B=0,G=0,R=255). Un píxel de la derecha de la primera fila: azul (B=255,R=0).
        Assert.True(buf[2] > 200 && buf[0] < 60, $"{buf[0]},{buf[1]},{buf[2]}");
        var right = (63 * 4);
        Assert.True(buf[right] > 200 && buf[right + 2] < 60, $"{buf[right]},{buf[right + 1]},{buf[right + 2]}");
    }

    [Fact]
    public void FrameRenderer_MatchesKaraokeRenderer_Exactly()
    {
        var s = new KaraokeStyle { FontSize = 100 };
        using var fr = new FrameRenderer(320, 180);
        var buf = new byte[fr.FrameBytes];
        fr.Render(ReferenceSong(), s, 11000, buf);
        using var bmp = Draw(320, 180, ReferenceSong(), s, 11000);
        Assert.Equal(Bytes(bmp), buf);
    }

    [Fact]
    public void FrameRenderer_Determinism_AndReuseAcrossFrames()
    {
        var s = new KaraokeStyle { FontSize = 100 };
        using var fr = new FrameRenderer(160, 90);
        var a = new byte[fr.FrameBytes];
        var b = new byte[fr.FrameBytes];
        var c = new byte[fr.FrameBytes];
        fr.Render(ReferenceSong(), s, 11000, a);
        fr.Render(ReferenceSong(), s, 16000, c); // otro instante en medio (sin texto)
        fr.Render(ReferenceSong(), s, 11000, b);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        // Un fotograma sin página no conserva restos del anterior.
        var empty = new byte[fr.FrameBytes];
        fr.Render([], s, 0, empty);
        Assert.Equal(empty, c);
    }

    [Fact]
    public void FrameRenderer_LargerDestination_IsAccepted_AndOnlyFrameBytesWritten()
    {
        using var fr = new FrameRenderer(16, 9);
        var buf = new byte[fr.FrameBytes + 8];
        Array.Fill(buf, (byte)0x7E);
        fr.Render([], new KaraokeStyle(), 0, buf);
        for (var i = fr.FrameBytes; i < buf.Length; i++)
            Assert.Equal(0x7E, buf[i]);
        Assert.Equal(255, buf[3]);
    }

    [Fact]
    public void FrameRenderer_TooSmallDestination_Throws()
    {
        using var fr = new FrameRenderer(16, 9);
        var buf = new byte[fr.FrameBytes - 1];
        Assert.ThrowsAny<ArgumentException>(() => fr.Render([], new KaraokeStyle(), 0, buf));
    }

    [Fact]
    public void FrameRenderer_Background_TallAndWide_Cover()
    {
        // Imagen alta 100x400 (rojo, verde, azul, amarillo) en 160x90: escala 1.6 -> 160x640; margen (640-90)/2 = 275;
        // bandas de 160: verde 160-320, azul 320-480. Visible 275-365: verde hasta y = 45, azul después.
        using var img = Bands(100, 400, false, SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow);
        using var fr = new FrameRenderer(160, 90) { Background = img };
        var buf = new byte[fr.FrameBytes];
        fr.Render([], new KaraokeStyle(), 0, buf);
        int Px(int x, int y) => (y * 160 + x) * 4;
        Assert.True(buf[Px(80, 10) + 1] > 240 && buf[Px(80, 10)] < 20, "verde arriba");
        Assert.True(buf[Px(80, 80)] > 240 && buf[Px(80, 80) + 1] < 20, "azul abajo");
    }
}
