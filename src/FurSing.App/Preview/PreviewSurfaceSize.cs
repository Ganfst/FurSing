namespace FurSing.App.Preview;

/// <summary>Tamaño de la superficie en la que se dibuja el cuadro de la vista previa según su calidad.</summary>
public static class PreviewSurfaceSize
{
    /// <summary>Lado mínimo: el dibujo no admite superficies más pequeñas que esto.</summary>
    public const int MinSide = 2;

    /// <summary>Por cuánto se divide cada lado del cuadro.</summary>
    public static int Divisor(PreviewQuality quality) => quality switch
    {
        PreviewQuality.Half => 2,
        PreviewQuality.Quarter => 4,
        _ => 1,
    };

    /// <summary>Ancho y alto, en píxeles del dispositivo, de la superficie para un cuadro de <paramref name="deviceWidth"/> × <paramref name="deviceHeight"/>.</summary>
    public static (int Width, int Height) For(PreviewQuality quality, int deviceWidth, int deviceHeight)
    {
        var divisor = Divisor(quality);
        return (Math.Max(MinSide, deviceWidth / divisor), Math.Max(MinSide, deviceHeight / divisor));
    }
}
