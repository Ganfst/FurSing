using System.Globalization;

namespace FurSing.Media.Export;

/// <summary>Construye la lista de argumentos de ffmpeg para una exportación.</summary>
public static class FfmpegArguments
{
    /// <summary>
    /// Argumentos de la petición, uno por elemento y sin comillas: van a
    /// <see cref="System.Diagnostics.ProcessStartInfo.ArgumentList"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Tamaño, fps, duración o codificador no válidos.</exception>
    public static IReadOnlyList<string> Build(VideoExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Width < 16 || request.Height < 16 || request.Width % 2 != 0 || request.Height % 2 != 0)
            throw new ArgumentException("El ancho y el alto deben ser pares y de al menos 16.", nameof(request));
        if (request.Fps is < 1 or > 120)
            throw new ArgumentException("Los fotogramas por segundo deben estar entre 1 y 120.", nameof(request));
        if (request.DurationMs <= 0)
            throw new ArgumentException("La duración debe ser mayor que cero.", nameof(request));

        if (string.Equals(Path.GetFullPath(request.OutputPath), Path.GetFullPath(request.AudioPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("El archivo de salida no puede ser el mismo que el de audio.", nameof(request));

        string[] encoderArguments = request.VideoEncoder switch
        {
            "libx264" => ["-c:v", "libx264", "-preset", "medium", "-crf", "18"],
            "h264_mf" => ["-c:v", "h264_mf", "-b:v", "8M"],
            _ => throw new ArgumentException("Codificador de video no admitido.", nameof(request)),
        };

        var size = string.Create(CultureInfo.InvariantCulture, $"{request.Width}x{request.Height}");
        var args = new List<string>
        {
            "-y", "-hide_banner", "-loglevel", "error",
            "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", size,
            "-framerate", request.Fps.ToString(CultureInfo.InvariantCulture), "-i", "pipe:0",
            "-i", request.AudioPath,
            "-map", "0:v:0", "-map", "1:a:0",
        };
        args.AddRange(encoderArguments);
        args.AddRange(["-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart"]);

        AddMetadata(args, "title", request.Title);
        AddMetadata(args, "artist", request.Artist);
        AddMetadata(args, "album", request.Album);

        args.Add(request.OutputPath);
        return args;
    }

    private static void AddMetadata(List<string> args, string key, string value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        args.Add("-metadata");
        args.Add($"{key}={value}");
    }
}
