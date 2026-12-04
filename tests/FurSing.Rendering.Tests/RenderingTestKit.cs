using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering.Tests;

/// <summary>Letra de referencia y utilidades de píxeles para las pruebas de dibujo.</summary>
internal static class RenderingTestKit
{
    public static LyricWord Word(string text, int? start = null, int? end = null) =>
        new() { Text = text, StartMs = start, EndMs = end };

    public static LyricLine Line(bool stanza, params LyricWord[] words) =>
        new() { StartsStanza = stanza, Words = [.. words] };

    /// <summary>
    /// Hola 10000-10400, mundo 10400-10900, cruel 10900-12000 / Adiós 12000-12500, luna 12500-14000 /
    /// (estrofa nueva) Vuelve 20000-20600, ya 20600-22100.
    /// </summary>
    public static List<LyricLine> SongE1() =>
    [
        Line(true, Word("Hola", 10000, 10400), Word("mundo", 10400, 10900), Word("cruel", 10900, 12000)),
        Line(false, Word("Adiós", 12000, 12500), Word("luna", 12500, 14000)),
        Line(true, Word("Vuelve", 20000, 20600), Word("ya", 20600, 22100)),
    ];

    /// <summary>Cada carácter mide la mitad del tamaño de fuente.</summary>
    public static float FakeMeasure(string text, float size) => text.Length * 10f * size / 20f;

    /// <summary>Dibuja un cuadro en un mapa de bits BGRA premultiplicado.</summary>
    public static SKBitmap RenderFrame(
        int width, int height, IReadOnlyList<LyricLine> lines, KaraokeStyle style, int timeMs, SKImage? background = null)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new KaraokeRenderer { Background = background };
        renderer.Draw(canvas, width, height, lines, style, timeMs);
        return bitmap;
    }

    /// <summary>Dibuja un cuadro del proyecto entero (con tarjeta de título) en un mapa de bits BGRA premultiplicado.</summary>
    public static SKBitmap RenderProject(int width, int height, KaraokeProject project, int timeMs, SKImage? background = null)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        using var renderer = new KaraokeRenderer { Background = background };
        renderer.Draw(canvas, width, height, project, timeMs);
        return bitmap;
    }

    /// <summary>Imagen con un color por celda; <paramref name="cells"/>[fila][columna].</summary>
    public static SKImage MakeImage(SKColor[][] cells)
    {
        using var bitmap = new SKBitmap(cells[0].Length, cells.Length);
        for (var y = 0; y < cells.Length; y++)
        {
            for (var x = 0; x < cells[y].Length; x++)
                bitmap.SetPixel(x, y, cells[y][x]);
        }

        return SKImage.FromBitmap(bitmap);
    }

    public static bool IsNear(SKColor actual, int r, int g, int b, int tolerance = 3) =>
        Math.Abs(actual.Red - r) <= tolerance && Math.Abs(actual.Green - g) <= tolerance && Math.Abs(actual.Blue - b) <= tolerance;

    /// <summary>Rectángulo que envuelve los píxeles que cumplen el predicado; <c>null</c> si no hay ninguno.</summary>
    public static (int Left, int Top, int Right, int Bottom)? Bounds(SKBitmap bitmap, Func<SKColor, bool> predicate)
    {
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (!predicate(bitmap.GetPixel(x, y)))
                    continue;

                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x);
                bottom = Math.Max(bottom, y);
            }
        }

        return right < 0 ? null : (left, top, right, bottom);
    }

    public static bool IsWhite(SKColor c) => c.Red > 220 && c.Green > 220 && c.Blue > 220;

    public static bool IsRed(SKColor c) => c.Red > 220 && c.Green < 40 && c.Blue < 40;
}
