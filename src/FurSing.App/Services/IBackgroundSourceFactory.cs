using FurSing.Core.Model;
using FurSing.Rendering;

namespace FurSing.App.Services;

/// <summary>Crea la fuente del fondo de un estilo; así los tests no necesitan FFmpeg ni archivos de video.</summary>
public interface IBackgroundSourceFactory
{
    /// <summary>
    /// La fuente del fondo del estilo, o <c>null</c> si dibuja el degradado (también cuando el archivo falta o no se puede
    /// leer). Quien la recibe debe liberarla. Un video necesita <paramref name="ffmpegPath"/> y se decodifica a
    /// <paramref name="width"/> × <paramref name="height"/> y <paramref name="framesPerSecond"/>; las imágenes no usan
    /// esos tres valores.
    /// </summary>
    /// <param name="exportMode">El video espera el fotograma exacto en lugar de dibujar el último que tenga.</param>
    IBackgroundSource? Create(KaraokeStyle style, string? ffmpegPath, int width, int height, int framesPerSecond, bool exportMode);
}
