namespace FurSing.Core.Transcription;

/// <summary>Avance de una transcripción.</summary>
/// <param name="Fraction">De 0 a 1 dentro de la fase; el programa solo informa cada unos 30 segundos de audio.</param>
public readonly record struct TranscriptionProgress(TranscriptionStage Stage, double Fraction);
