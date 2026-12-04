namespace FurSing.Core.Model;

/// <summary>Opciones del video exportado.</summary>
public sealed class ExportSettings
{
    public int Width { get; set; } = 1920;

    public int Height { get; set; } = 1080;

    public int Fps { get; set; } = 30;
}
