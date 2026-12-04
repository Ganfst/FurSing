namespace FurSing.Core.Model;

/// <summary>Referencia al archivo de audio del proyecto. El audio no se copia dentro del <c>.fursing</c>.</summary>
public sealed class AudioReference
{
    /// <summary>Ruta del archivo. En memoria es absoluta; en disco puede ser relativa a la carpeta del proyecto.</summary>
    public required string Path { get; set; }

    public int DurationMs { get; set; }
}
