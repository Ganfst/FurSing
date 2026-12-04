namespace FurSing.Core.Transcription;

/// <summary>Una palabra reconocida; los tiempos son un borrador, no una medida.</summary>
/// <param name="Confidence">La probabilidad más baja entre las piezas que forman la palabra, de 0 a 1.</param>
public sealed record TranscribedWord(string Text, int StartMs, int EndMs, double Confidence);
