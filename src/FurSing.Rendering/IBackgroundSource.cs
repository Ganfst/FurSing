using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Lo que se ve detrás de la letra en un instante: una imagen, varias, un video…</summary>
public interface IBackgroundSource : IDisposable
{
    /// <summary>
    /// Dibuja el fondo del instante pedido en el lienzo, ya escalado para cubrirlo. Devuelve <c>false</c> si todavía
    /// no tiene nada que dibujar; entonces se usa el degradado.
    /// </summary>
    bool Draw(SKCanvas canvas, int width, int height, int timeMs);
}
