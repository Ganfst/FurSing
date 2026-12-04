namespace FurSing.Core.Transcription;

/// <summary>Nivel de calidad de la transcripción: más fiel significa un modelo más grande y más lento.</summary>
public enum TranscriptionQuality
{
    /// <summary>Rápida.</summary>
    Fast,

    /// <summary>Media.</summary>
    Medium,

    /// <summary>Fiel.</summary>
    Faithful,
}
