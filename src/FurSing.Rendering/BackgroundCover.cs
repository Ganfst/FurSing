using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Dibujo de una imagen que cubre todo el lienzo sin deformarse.</summary>
public static class BackgroundCover
{
    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>
    /// Escala la imagen hasta cubrir <paramref name="width"/> × <paramref name="height"/> y recorta lo que sobra por
    /// igual a los lados. <paramref name="paint"/> permite dibujarla con opacidad.
    /// </summary>
    public static void Draw(SKCanvas canvas, SKImage image, int width, int height, SKPaint? paint = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(image);

        var scale = Math.Max(width / (double)image.Width, height / (double)image.Height);
        var cropWidth = (float)(width / scale);
        var cropHeight = (float)(height / scale);
        var left = (image.Width - cropWidth) / 2f;
        var top = (image.Height - cropHeight) / 2f;
        var source = new SKRect(left, top, left + cropWidth, top + cropHeight);
        canvas.DrawImage(image, source, new SKRect(0, 0, width, height), Sampling, paint);
    }
}
