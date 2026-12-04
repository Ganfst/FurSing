namespace FurSing.Core.Transcription;

/// <summary>Un archivo de modelo que se puede descargar.</summary>
/// <param name="Sha256">64 dígitos hexadecimales en minúsculas.</param>
/// <param name="DtwPreset">Preajuste de <c>-dtw</c> que corresponde a este modelo.</param>
public sealed record WhisperModel(TranscriptionQuality Quality, string FileName, string Url, long Bytes, string Sha256, string DtwPreset);
