using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>
/// Fondo de varias imágenes que se turnan con un fundido. Las decodifica cuando hacen falta y guarda como mucho las
/// dos que se ven; una que no se puede cargar se salta. Se usa desde un solo hilo.
/// </summary>
public sealed class SlideshowBackgroundSource : IBackgroundSource
{
    private readonly string[] _paths;
    private readonly double _slideSeconds;
    private readonly int _transitionMs;
    private readonly HashSet<int> _unusable = [];
    private readonly Dictionary<int, SKImage> _loaded = [];

    public SlideshowBackgroundSource(IEnumerable<string> paths, double slideSeconds, int transitionMs)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = [.. paths];
        _slideSeconds = slideSeconds;
        _transitionMs = transitionMs;
    }

    public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
    {
        // Cada imagen que falla sale de la cuenta y el reparto se calcula de nuevo con las que quedan.
        while (true)
        {
            var usable = Enumerable.Range(0, _paths.Length).Where(i => !_unusable.Contains(i)).ToArray();
            var frame = SlideshowTiming.At(timeMs, usable.Length, _slideSeconds, _transitionMs);
            if (frame.Current < 0)
                return false;

            var currentIndex = usable[frame.Current];
            var nextIndex = frame.Next < 0 ? -1 : usable[frame.Next];
            var current = Get(currentIndex);
            var next = nextIndex < 0 ? null : Get(nextIndex);
            if (current is null || (nextIndex >= 0 && next is null))
                continue;

            Release(currentIndex, nextIndex);
            BackgroundCover.Draw(canvas, current, width, height);
            if (next is not null)
            {
                using var paint = new SKPaint { Color = new SKColor(0, 0, 0, (byte)Math.Round(Math.Clamp(frame.NextOpacity, 0, 1) * 255)) };
                BackgroundCover.Draw(canvas, next, width, height, paint);
            }

            return true;
        }
    }

    public void Dispose()
    {
        foreach (var image in _loaded.Values)
            image.Dispose();

        _loaded.Clear();
    }

    private SKImage? Get(int index)
    {
        if (_loaded.TryGetValue(index, out var cached))
            return cached;

        var image = BackgroundImage.TryLoad(_paths[index]);
        if (image is null)
            _unusable.Add(index);
        else
            _loaded[index] = image;

        return image;
    }

    private void Release(int keepA, int keepB)
    {
        foreach (var index in _loaded.Keys.Where(i => i != keepA && i != keepB).ToArray())
        {
            _loaded[index].Dispose();
            _loaded.Remove(index);
        }
    }
}
