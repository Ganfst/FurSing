namespace FurSing.Core.Model;

/// <summary>Datos de la canción. Se guardan en el proyecto y se incrustan en el video exportado.</summary>
public sealed class SongMetadata
{
    public string Title { get; set; } = "";

    public string Artist { get; set; } = "";

    public string Album { get; set; } = "";
}
