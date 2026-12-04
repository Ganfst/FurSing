namespace FurSing.Media.Transcription;

/// <summary>Bytes descargados del total esperado (contando lo que ya había de un intento anterior).</summary>
public readonly record struct DownloadProgress(long BytesDone, long TotalBytes);
