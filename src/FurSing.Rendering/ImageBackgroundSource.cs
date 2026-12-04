using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Fondo de una sola imagen.</summary>
public sealed class ImageBackgroundSource : IBackgroundSource
{
    private readonly bool _ownsImage;
    private SKImage? _image;

    /// <summary>Usa una imagen ya cargada. Con <paramref name="ownsImage"/> la libera al terminar; si no, sigue siendo de quien la dio.</summary>
    public ImageBackgroundSource(SKImage image, bool ownsImage = false)
    {
        ArgumentNullException.ThrowIfNull(image);
        _image = image;
        _ownsImage = ownsImage;
    }

    /// <summary>La imagen que dibuja.</summary>
    public SKImage? Image => _image;

    /// <summary>Carga la imagen de un archivo; <c>null</c> si no existe o no se puede decodificar.</summary>
    public static ImageBackgroundSource? TryLoad(string path) =>
        BackgroundImage.TryLoad(path) is { } image ? new ImageBackgroundSource(image, ownsImage: true) : null;

    public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
    {
        if (_image is null)
            return false;

        BackgroundCover.Draw(canvas, _image, width, height);
        return true;
    }

    public void Dispose()
    {
        if (_ownsImage)
            _image?.Dispose();

        _image = null;
    }
}
