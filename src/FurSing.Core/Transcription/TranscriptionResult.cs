namespace FurSing.Core.Transcription;

/// <summary>Lo que reconoció el programa: el idioma y los tramos, en orden.</summary>
/// <param name="Language">Código de idioma; vacío si el archivo no lo traía.</param>
public sealed record TranscriptionResult(string Language, IReadOnlyList<TranscribedSegment> Segments)
{
    /// <summary>Resultado sin ningún tramo.</summary>
    public static TranscriptionResult Empty { get; } = new(string.Empty, []);
}
