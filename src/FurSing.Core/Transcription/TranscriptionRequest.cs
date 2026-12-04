namespace FurSing.Core.Transcription;

/// <summary>Lo que hace falta para transcribir una canción.</summary>
/// <param name="EnginePath">Ruta de <c>whisper-cli.exe</c>.</param>
/// <param name="DtwPreset">Preajuste de tiempos por palabra que corresponde al modelo (véase <see cref="WhisperModel"/>).</param>
/// <param name="Language">Código de idioma o <c>auto</c>.</param>
/// <param name="Threads">Hilos que puede usar el programa.</param>
public sealed record TranscriptionRequest(string AudioPath, string EnginePath, string ModelPath, string DtwPreset, string Language, int Threads);
