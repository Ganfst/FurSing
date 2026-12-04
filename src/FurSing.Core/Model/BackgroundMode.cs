namespace FurSing.Core.Model;

/// <summary>Qué fuente dibuja lo que hay detrás de la letra.</summary>
public enum BackgroundMode
{
    /// <summary>El degradado de FurSing.</summary>
    Default,

    /// <summary>Una sola imagen, la de <see cref="KaraokeStyle.Background"/>.</summary>
    Image,

    /// <summary>Varias imágenes que se turnan, las de <see cref="KaraokeStyle.BackgroundImages"/>.</summary>
    Slideshow,

    /// <summary>Un video en bucle, el de <see cref="KaraokeStyle.BackgroundVideo"/>.</summary>
    Video,
}
