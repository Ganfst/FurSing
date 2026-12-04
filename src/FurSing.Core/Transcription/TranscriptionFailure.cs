namespace FurSing.Core.Transcription;

/// <summary>Por qué falló una transcripción.</summary>
public enum TranscriptionFailure
{
    /// <summary>No se encuentra el programa de reconocimiento.</summary>
    EngineMissing,

    /// <summary>No se encuentra el archivo del modelo.</summary>
    ModelMissing,

    /// <summary>Falta el runtime de Visual C++ que necesita el programa.</summary>
    RuntimeMissing,

    /// <summary>No se pudo leer el audio.</summary>
    AudioUnreadable,

    /// <summary>El programa terminó con error.</summary>
    EngineFailed,

    /// <summary>El programa terminó sin dejar un resultado legible.</summary>
    NoResult,
}
