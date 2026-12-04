namespace FurSing.Core.Timing;

/// <summary>
/// Correspondencia entre los fotogramas de un video y el tiempo del audio. La usan el dibujo de
/// cada fotograma y el codificador, para que los dos cuenten exactamente lo mismo.
/// </summary>
public static class VideoFrames
{
    /// <summary>
    /// Fotogramas necesarios para cubrir una duración: <c>duración × fps / 1000</c> redondeado hacia
    /// arriba, y al menos uno.
    /// </summary>
    public static int Count(int durationMs, int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(durationMs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        return checked((int)Math.Max(1, ((long)durationMs * fps + 999) / 1000));
    }

    /// <summary>Instante, en milisegundos, que muestra el fotograma <paramref name="frameIndex"/>: <c>n × 1000 / fps</c>.</summary>
    public static int TimeMs(int frameIndex, int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        return checked((int)(frameIndex * 1000L / fps));
    }
}
