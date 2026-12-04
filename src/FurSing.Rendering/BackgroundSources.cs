using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Elige la fuente de fondo de un estilo entre las que no necesitan FFmpeg.</summary>
public static class BackgroundSources
{
    /// <summary>
    /// La fuente de imagen o de pase de imágenes del estilo; <c>null</c> si dibuja el degradado, si es un video (que
    /// crea quien tiene FFmpeg) o si no hay imagen utilizable. Quien la recibe debe liberarla.
    /// </summary>
    public static IBackgroundSource? Create(KaraokeStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        return style.BackgroundMode switch
        {
            BackgroundMode.Image when !string.IsNullOrEmpty(style.Background) => ImageBackgroundSource.TryLoad(style.Background),
            BackgroundMode.Slideshow when style.BackgroundImages.Count > 0 =>
                new SlideshowBackgroundSource(style.BackgroundImages, style.SlideSeconds, style.SlideTransitionMs),
            _ => null,
        };
    }
}
