namespace FurSing.App.Preview;

/// <summary>Tamaño al que se decodifica el video de fondo en la vista previa; solo depende de la calidad.</summary>
public static class PreviewVideoSize
{
    public static (int Width, int Height) For(PreviewQuality quality) => quality switch
    {
        PreviewQuality.Half => (640, 360),
        PreviewQuality.Quarter => (320, 180),
        _ => (1280, 720),
    };

    /// <summary>Cuadros por segundo del video de fondo: el de la vista previa sin pasar de 30, que es lo que cabe en el hilo de lectura.</summary>
    public static int FramesPerSecond(int previewFps) => Math.Clamp(previewFps, 1, 30);
}
