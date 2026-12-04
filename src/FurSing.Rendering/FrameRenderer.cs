using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Dibuja cuadros completos en memoria y entrega sus píxeles; es lo que usa la exportación.</summary>
public sealed class FrameRenderer : IDisposable
{
    private readonly SKSurface _surface;
    private readonly KaraokeRenderer _renderer = new();

    /// <summary>Crea una superficie BGRA8888 premultiplicada de <paramref name="width"/> × <paramref name="height"/>.</summary>
    public FrameRenderer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        _surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("No se pudo crear la superficie de dibujo.");
    }

    /// <summary>Ancho del cuadro en píxeles.</summary>
    public int Width { get; }

    /// <summary>Alto del cuadro en píxeles.</summary>
    public int Height { get; }

    /// <summary>Bytes de un cuadro: ancho × alto × 4.</summary>
    public int FrameBytes => checked(Width * Height * 4);

    /// <summary>Imagen de fondo; la posee quien la asigna. <c>null</c> usa el fondo predeterminado.</summary>
    public SKImage? Background
    {
        get => _renderer.Background;
        set => _renderer.Background = value;
    }

    /// <summary>Qué se dibuja detrás de la letra; lo posee quien lo asigna. <c>null</c> usa el degradado.</summary>
    public IBackgroundSource? BackgroundSource
    {
        get => _renderer.BackgroundSource;
        set => _renderer.BackgroundSource = value;
    }

    /// <summary>Volumen del audio en un instante, para el fondo reactivo.</summary>
    public Func<int, float>? AudioLevel
    {
        get => _renderer.AudioLevel;
        set => _renderer.AudioLevel = value;
    }

    /// <summary>Idiomas del proyecto, para elegir la tipografía de reserva de los caracteres que la fuente no tiene.</summary>
    public IReadOnlyList<string> LanguageHints
    {
        get => _renderer.LanguageHints;
        set => _renderer.LanguageHints = value;
    }

    /// <summary>
    /// Dibuja el cuadro de <paramref name="timeMs"/> y copia sus píxeles (BGRA, primera fila arriba, sin relleno)
    /// en <paramref name="destination"/>, que debe tener al menos <see cref="FrameBytes"/> bytes.
    /// </summary>
    public void Render(IReadOnlyList<LyricLine> lines, KaraokeStyle style, int timeMs, Span<byte> destination)
    {
        if (destination.Length < FrameBytes)
            throw new ArgumentException($"El destino necesita al menos {FrameBytes} bytes.", nameof(destination));

        _renderer.Draw(_surface.Canvas, Width, Height, lines, style, timeMs);
        CopyPixels(destination);
    }

    private void CopyPixels(Span<byte> destination)
    {
        using var pixmap = _surface.PeekPixels()
            ?? throw new InvalidOperationException("No se pudo leer la superficie de dibujo.");
        var source = pixmap.GetPixelSpan();
        var rowBytes = Width * 4;
        for (var y = 0; y < Height; y++)
            source.Slice(y * pixmap.RowBytes, rowBytes).CopyTo(destination.Slice(y * rowBytes, rowBytes));
    }

    /// <summary>
    /// Como el otro <c>Render</c> pero con todo el proyecto: dibuja también la tarjeta de título y usa los idiomas del
    /// proyecto en lugar de <see cref="LanguageHints"/>.
    /// </summary>
    public void Render(KaraokeProject project, int timeMs, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (destination.Length < FrameBytes)
            throw new ArgumentException($"El destino necesita al menos {FrameBytes} bytes.", nameof(destination));

        _renderer.Draw(_surface.Canvas, Width, Height, project, timeMs);
        CopyPixels(destination);
    }

    /// <summary>Libera la superficie y las tipografías. No libera la fuente de fondo.</summary>
    public void Dispose()
    {
        _renderer.Dispose();
        _surface.Dispose();
    }
}
