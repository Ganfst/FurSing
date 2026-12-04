using FurSing.Media.Background;
using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.App.Preview;

/// <summary>
/// Envuelve la fuente de fondo para saber si en el último pintado tuvo algo que dibujar, o solo el fotograma de una
/// posición anterior. No la libera: es de quien la pasó.
/// </summary>
internal sealed class ObservedBackgroundSource(IBackgroundSource inner) : IBackgroundSource
{
    public IBackgroundSource Inner { get; } = inner;

    /// <summary>Se pidió el fondo y la fuente no tenía nada que dibujar o dibujó un fotograma que ya no toca.</summary>
    public bool HadNothing { get; private set; }

    public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
    {
        var drawn = Inner.Draw(canvas, width, height, timeMs);
        HadNothing = !drawn || Inner is VideoBackgroundSource { ShowsStaleFrame: true };
        return drawn;
    }

    public void ForgetLastDraw() => HadNothing = false;

    public void Dispose()
    {
    }
}
