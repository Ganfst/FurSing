using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering.Tests.Contract;

/// <summary>Utilidades de las pruebas de contrato (caja negra) derivadas solo del plan M5.</summary>
internal static class ContractKit
{
    /// <summary>Palabra con tiempos opcionales.</summary>
    public static LyricWord W(string text, int? start = null, int? end = null) =>
        new() { Text = text, StartMs = start, EndMs = end };

    public static LyricLine L(bool stanza, params LyricWord[] words) =>
        new() { StartsStanza = stanza, Words = [.. words] };

    /// <summary>Canción de referencia del plan (L0, L1, L2 con nueva estrofa).</summary>
    public static List<LyricLine> ReferenceSong() =>
    [
        L(false, W("Hola", 10000, 10400), W("mundo", 10400, 10900), W("cruel", 10900, 12000)),
        L(false, W("Adiós", 12000, 12500), W("luna", 12500, 14000)),
        L(true, W("Vuelve", 20000, 20600), W("ya", 20600, 22100)),
    ];

    /// <summary>Medida falsa: cada carácter mide 10 × fontSize / 20 de ancho.</summary>
    public static float FakeMeasure(string text, float fontSize) => text.Length * 10f * fontSize / 20f;

    public static SKBitmap NewBitmap(int w, int h) => new(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);

    /// <summary>Dibuja un fotograma con KaraokeRenderer en un bitmap nuevo.</summary>
    public static SKBitmap Draw(int w, int h, IReadOnlyList<LyricLine> lines, KaraokeStyle style, int timeMs,
                                SKImage? background = null)
    {
        var bmp = NewBitmap(w, h);
        using var canvas = new SKCanvas(bmp);
        using var renderer = new KaraokeRenderer { Background = background };
        renderer.Draw(canvas, w, h, lines, style, timeMs);
        return bmp;
    }

    public static byte[] Bytes(SKBitmap bmp) => bmp.GetPixelSpan().ToArray();

    /// <summary>Imagen con bandas de color; horizontal = bandas lado a lado, si no apiladas.</summary>
    public static SKImage Bands(int w, int h, bool horizontal, params SKColor[] colors)
    {
        using var bmp = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var c = new SKCanvas(bmp))
        {
            using var paint = new SKPaint { Color = SKColors.Black };
            for (var i = 0; i < colors.Length; i++)
            {
                paint.Color = colors[i];
                var rect = horizontal
                    ? new SKRect(w * i / (float)colors.Length, 0, w * (i + 1) / (float)colors.Length, h)
                    : new SKRect(0, h * i / (float)colors.Length, w, h * (i + 1) / (float)colors.Length);
                c.DrawRect(rect, paint);
            }
        }
        return SKImage.FromBitmap(bmp);
    }

    public static bool Near(SKColor c, byte r, byte g, byte b, int tol = 3) =>
        Math.Abs(c.Red - r) <= tol && Math.Abs(c.Green - g) <= tol && Math.Abs(c.Blue - b) <= tol;

    /// <summary>Caja que envuelve los píxeles del color exacto (con tolerancia); null si no hay ninguno.</summary>
    public static (int MinX, int MinY, int MaxX, int MaxY, int Count)? Box(SKBitmap bmp, byte r, byte g, byte b, int tol = 0)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, n = 0;
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
            {
                if (!Near(bmp.GetPixel(x, y), r, g, b, tol)) continue;
                n++;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
        return n == 0 ? null : (minX, minY, maxX, maxY, n);
    }

    public static string TempPath(string ext) =>
        Path.Combine(Path.GetTempPath(), "fursing-contract-" + Guid.NewGuid().ToString("N") + ext);
}
