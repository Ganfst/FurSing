using SkiaSharp;

namespace FurSing.Rendering.Tests;

/// <summary>Comparaciones de píxeles entre un cuadro y el mismo cuadro sin letra.</summary>
internal static class PixelDiff
{
    /// <summary>Suma de las diferencias absolutas por canal.</summary>
    public static long Total(SKBitmap a, SKBitmap b)
    {
        long total = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
                total += Channels(a.GetPixel(x, y), b.GetPixel(x, y));
        }

        return total;
    }

    /// <summary>Mayor diferencia en un solo canal entre los dos cuadros.</summary>
    public static int Max(SKBitmap a, SKBitmap b)
    {
        var max = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                var p = a.GetPixel(x, y);
                var q = b.GetPixel(x, y);
                max = Math.Max(max, Math.Max(Math.Abs(p.Red - q.Red), Math.Max(Math.Abs(p.Green - q.Green), Math.Abs(p.Blue - q.Blue))));
            }
        }

        return max;
    }

    /// <summary>Rectángulo de los píxeles que difieren del fondo en más de <paramref name="threshold"/> sumando los canales.</summary>
    public static (int Left, int Top, int Right, int Bottom)? Bounds(SKBitmap frame, SKBitmap background, int threshold) =>
        Bounded(frame, (x, y) => Channels(frame.GetPixel(x, y), background.GetPixel(x, y)) > threshold);

    /// <summary>Rectángulo de los píxeles que cumplen el predicado.</summary>
    public static (int Left, int Top, int Right, int Bottom)? Bounds(SKBitmap frame, Func<SKColor, bool> predicate) =>
        Bounded(frame, (x, y) => predicate(frame.GetPixel(x, y)));

    public static int Count(SKBitmap frame, Func<SKColor, bool> predicate)
    {
        var count = 0;
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                if (predicate(frame.GetPixel(x, y)))
                    count++;
            }
        }

        return count;
    }

    private static int Channels(SKColor p, SKColor q) =>
        Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue);

    private static (int Left, int Top, int Right, int Bottom)? Bounded(SKBitmap frame, Func<int, int, bool> hit)
    {
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                if (!hit(x, y))
                    continue;

                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x);
                bottom = Math.Max(bottom, y);
            }
        }

        return right < 0 ? null : (left, top, right, bottom);
    }
}
