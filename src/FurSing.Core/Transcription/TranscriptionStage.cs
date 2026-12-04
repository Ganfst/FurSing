namespace FurSing.Core.Transcription;

/// <summary>Fase de una transcripción en curso.</summary>
public enum TranscriptionStage
{
    PreparingAudio,
    Recognising,
    ReadingResult,
}
