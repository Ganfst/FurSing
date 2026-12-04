namespace FurSing.Media.Transcription;

/// <summary>Fallo de una descarga o de una instalación; es el único error que ve quien la pide.</summary>
public sealed class DownloadException : Exception
{
    public DownloadException(DownloadFailure reason, string message, Exception? innerException = null)
        : base(message, innerException) => Reason = reason;

    public DownloadFailure Reason { get; }
}
