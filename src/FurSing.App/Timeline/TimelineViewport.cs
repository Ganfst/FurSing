namespace FurSing.App.Timeline;

/// <summary>
/// Qué tramo del audio se ve en la línea de tiempo: convierte entre milisegundos y píxeles y aplica
/// el zoom y el desplazamiento. No depende de WPF, para poder probarla.
/// </summary>
public sealed class TimelineViewport
{
    public const double MinPixelsPerSecond = 20;
    public const double MaxPixelsPerSecond = 1200;
    public const double DefaultPixelsPerSecond = 120;

    // Margen que queda a la derecha del final del audio al desplazarse hasta el tope.
    private const double EndPaddingPixels = 48;

    private double _width;
    private int _durationMs;

    /// <summary>Escala: píxeles por segundo de audio.</summary>
    public double PixelsPerSecond { get; private set; } = DefaultPixelsPerSecond;

    /// <summary>Instante, en milisegundos, que queda en el borde izquierdo.</summary>
    public double OffsetMs { get; private set; }

    /// <summary>Ancho visible, en píxeles.</summary>
    public double Width
    {
        get => _width;
        set
        {
            _width = Math.Max(0, value);
            ScrollTo(OffsetMs);
        }
    }

    /// <summary>Duración del audio, en milisegundos.</summary>
    public int DurationMs
    {
        get => _durationMs;
        set
        {
            _durationMs = Math.Max(0, value);
            ScrollTo(OffsetMs);
        }
    }

    /// <summary>Milisegundos de audio que caben en el ancho visible.</summary>
    public double VisibleMs => Width * 1000 / PixelsPerSecond;

    /// <summary>Mayor desplazamiento posible: el final del audio queda cerca del borde derecho.</summary>
    public double MaxOffsetMs => Math.Max(0, DurationMs + EndPaddingPixels * 1000 / PixelsPerSecond - VisibleMs);

    public double TimeToX(double ms) => (ms - OffsetMs) * PixelsPerSecond / 1000;

    public double XToTime(double x) => OffsetMs + x * 1000 / PixelsPerSecond;

    /// <summary>Convierte una distancia en píxeles a milisegundos con la escala actual.</summary>
    public double PixelsToMs(double pixels) => pixels * 1000 / PixelsPerSecond;

    public void ScrollTo(double offsetMs) => OffsetMs = Math.Clamp(offsetMs, 0, MaxOffsetMs);

    public void ScrollBy(double deltaMs) => ScrollTo(OffsetMs + deltaMs);

    /// <summary>Multiplica la escala manteniendo fijo el instante que está bajo <paramref name="anchorX"/>.</summary>
    public void Zoom(double factor, double anchorX)
    {
        if (factor <= 0 || double.IsNaN(factor))
            return;

        var anchorMs = XToTime(anchorX);
        PixelsPerSecond = Math.Clamp(PixelsPerSecond * factor, MinPixelsPerSecond, MaxPixelsPerSecond);
        ScrollTo(anchorMs - anchorX * 1000 / PixelsPerSecond);
    }

    /// <summary>
    /// Sigue al cursor de reproducción: si el instante queda fuera de la franja cómoda de la vista,
    /// se desplaza para dejarlo cerca del borde izquierdo. Devuelve <c>true</c> si se movió.
    /// </summary>
    /// <param name="onlyIfHidden">
    /// Con <c>true</c> solo se desplaza si el instante no se ve en absoluto: es lo que conviene con el
    /// audio en pausa, para que un clic cerca del borde no mueva la vista.
    /// </param>
    public bool Follow(double ms, bool onlyIfHidden = false)
    {
        if (Width <= 0)
            return false;

        var x = TimeToX(ms);
        var (from, to) = onlyIfHidden ? (0.0, Width) : (Width * 0.05, Width * 0.85);
        if (x >= from && x <= to)
            return false;

        var before = OffsetMs;
        ScrollTo(ms - VisibleMs * 0.15);
        return Math.Abs(OffsetMs - before) > 0.5;
    }
}
