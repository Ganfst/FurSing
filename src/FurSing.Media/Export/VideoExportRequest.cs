namespace FurSing.Media.Export;

/// <summary>Todo lo que FFmpeg necesita para generar el video.</summary>
/// <param name="FfmpegPath">Ruta de ffmpeg.exe.</param>
/// <param name="AudioPath">Archivo de audio original.</param>
/// <param name="OutputPath">Archivo MP4 de salida.</param>
/// <param name="Width">Ancho en píxeles (par, al menos 16).</param>
/// <param name="Height">Alto en píxeles (par, al menos 16).</param>
/// <param name="Fps">Fotogramas por segundo (1 a 120).</param>
/// <param name="DurationMs">Duración del video en milisegundos.</param>
/// <param name="Title">Título para los metadatos (puede estar vacío).</param>
/// <param name="Artist">Artista para los metadatos (puede estar vacío).</param>
/// <param name="Album">Álbum para los metadatos (puede estar vacío).</param>
/// <param name="VideoEncoder">«libx264» o «h264_mf».</param>
public sealed record VideoExportRequest(
    string FfmpegPath, string AudioPath, string OutputPath,
    int Width, int Height, int Fps, int DurationMs,
    string Title, string Artist, string Album,
    string VideoEncoder);
