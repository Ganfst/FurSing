namespace FurSing.Rendering;

/// <summary>Qué imágenes del pase se ven en un instante: la actual y, durante el fundido, la siguiente con su opacidad.</summary>
/// <param name="Current">Posición de la imagen que está, o -1 si no hay imágenes.</param>
/// <param name="Next">Posición de la que entra, o -1 si no hay fundido.</param>
/// <param name="NextOpacity">Opacidad de la que entra, de 0 a 1.</param>
public readonly record struct SlideshowFrame(int Current, int Next, double NextOpacity);
