namespace FurSing.App.ViewModels;

/// <summary>Una resolución de video que se puede elegir al exportar.</summary>
public sealed record ResolutionOption(int Width, int Height)
{
    /// <summary>Texto para la lista, por ejemplo «1920 × 1080».</summary>
    public string Label => $"{Width} × {Height}";
}
