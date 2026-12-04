using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Carga de la imagen de fondo.</summary>
public static class BackgroundImage
{
    /// <summary>
    /// Abre una imagen (JPG, PNG…) y la decodifica por completo. Devuelve <c>null</c> si el archivo no existe, no se
    /// puede leer o no es una imagen. No deja el archivo abierto. Quien la llama debe liberar la imagen.
    /// </summary>
    public static SKImage? TryLoad(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            if (!File.Exists(path))
                return null;

            var bytes = File.ReadAllBytes(path);
            using var bitmap = SKBitmap.Decode(bytes);
            return bitmap is null ? null : SKImage.FromBitmap(bitmap);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or OutOfMemoryException
            or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
