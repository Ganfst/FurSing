namespace FurSing.Core.Transcription;

/// <summary>Fallo de una transcripción; es el único tipo de error que ve quien la pide.</summary>
public sealed class TranscriptionException : Exception
{
    public TranscriptionException(TranscriptionFailure reason, string message, string? details = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = reason;
        Details = details;
    }

    public TranscriptionFailure Reason { get; }

    /// <summary>Las últimas líneas que escribió el programa, si las hay.</summary>
    public string? Details { get; }
}
