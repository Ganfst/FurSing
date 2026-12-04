namespace FurSing.Media.Export;

/// <summary>La exportación falló. <see cref="Details"/> guarda las últimas líneas que escribió FFmpeg.</summary>
public sealed class VideoExportException : Exception
{
    public VideoExportException(string message, string details, Exception? innerException = null)
        : base(message, innerException)
    {
        Details = details;
    }

    /// <summary>Últimas líneas de la salida de error de FFmpeg (puede estar vacío).</summary>
    public string Details { get; }
}
