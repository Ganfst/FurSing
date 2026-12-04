using System.Globalization;

namespace FurSing.Media.Background;

/// <summary>Construye la lista de argumentos de ffmpeg que decodifica el video de fondo.</summary>
public static class VideoBackgroundArguments
{
    /// <summary>
    /// Argumentos, uno por elemento y sin comillas: el video en bucle sin fin desde <paramref name="startMs"/>,
    /// escalado y recortado para cubrir <paramref name="width"/> × <paramref name="height"/>, sin audio, como
    /// fotogramas BGRA crudos por la salida estándar.
    /// </summary>
    public static IReadOnlyList<string> Build(string videoPath, int width, int height, int framesPerSecond, int startMs)
    {
        ArgumentException.ThrowIfNullOrEmpty(videoPath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(framesPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegative(startMs);

        var size = string.Create(CultureInfo.InvariantCulture, $"{width}:{height}");
        var filter = string.Create(
            CultureInfo.InvariantCulture,
            $"fps={framesPerSecond},scale={size}:force_original_aspect_ratio=increase,crop={size},setsar=1");

        return
        [
            "-hide_banner", "-loglevel", "error", "-nostdin",
            "-ss", (startMs / 1000.0).ToString("0.###", CultureInfo.InvariantCulture),
            "-stream_loop", "-1",
            "-i", videoPath,
            "-an", "-sn", "-dn",
            "-vf", filter,
            "-pix_fmt", "bgra",
            "-f", "rawvideo",
            "pipe:1",
        ];
    }
}
