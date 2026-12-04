namespace FurSing.Core.Transcription;

/// <summary>Reconoce la letra de una canción; la aplicación usa sustitutos en sus pruebas.</summary>
public interface ITranscriptionEngine
{
    /// <exception cref="TranscriptionException">No se pudo transcribir.</exception>
    /// <exception cref="OperationCanceledException">Se canceló.</exception>
    Task<TranscriptionResult> TranscribeAsync(TranscriptionRequest request, IProgress<TranscriptionProgress>? progress, CancellationToken cancellationToken);
}
