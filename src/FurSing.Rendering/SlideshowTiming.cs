using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Reparto del tiempo entre las imágenes de un pase.</summary>
public static class SlideshowTiming
{
    /// <summary>
    /// La imagen <c>floor(t / segundos) mod cantidad</c>; en los últimos <paramref name="transitionMs"/> de cada turno
    /// entra la siguiente. Con menos de dos imágenes o con corte (0) nunca hay fundido.
    /// </summary>
    public static SlideshowFrame At(int timeMs, int count, double slideSeconds, int transitionMs)
    {
        if (count <= 0)
            return new SlideshowFrame(-1, -1, 0);

        var slotMs = Math.Max(1L, (long)Math.Round(StyleLimits.ClampSlideSeconds(slideSeconds) * 1000));
        var time = Math.Max(0L, timeMs);
        var current = (int)(time / slotMs % count);
        var fade = Math.Min(StyleLimits.ClampSlideTransitionMs(transitionMs), slotMs);
        if (count < 2 || fade <= 0)
            return new SlideshowFrame(current, -1, 0);

        var into = time % slotMs - (slotMs - fade);
        return into < 0
            ? new SlideshowFrame(current, -1, 0)
            : new SlideshowFrame(current, (current + 1) % count, into / (double)fade);
    }
}
