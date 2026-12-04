using FurSing.Core.Transcription;

namespace FurSing.App.Services;

/// <summary>Un motor sin programa: toda petición falla con «falta el programa». Es lo que usa un viewmodel al que nadie dio otro.</summary>
public sealed class NullTranscriptionEngine : ITranscriptionEngine
{
    public Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request, IProgress<TranscriptionProgress>? progress, CancellationToken cancellationToken) =>
        Task.FromException<TranscriptionResult>(
            new TranscriptionException(TranscriptionFailure.EngineMissing, "No hay programa de transcripción."));
}
