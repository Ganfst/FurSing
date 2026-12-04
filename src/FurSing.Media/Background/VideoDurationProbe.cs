using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FurSing.Media.Background;

/// <summary>Lee la duración de un video con ffprobe, o con la salida de «ffmpeg -i» si no hay ffprobe.</summary>
public static partial class VideoDurationProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>Duración en milisegundos; 0 si no se pudo saber (el archivo falta o no es un video).</summary>
    public static int ReadDurationMs(string ffmpegPath, string videoPath)
    {
        var probePath = Path.Combine(Path.GetDirectoryName(ffmpegPath) ?? "", "ffprobe.exe");
        if (File.Exists(probePath))
        {
            var output = Run(probePath, ["-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", videoPath]);
            if (output is not null && ParseSeconds(output) is { } fromProbe)
                return fromProbe;
        }

        var text = Run(ffmpegPath, ["-hide_banner", "-i", videoPath]);
        return text is null ? 0 : ParseBanner(text) ?? 0;
    }

    /// <summary>Segundos de la primera línea con un número, como los escribe ffprobe; <c>null</c> si no hay.</summary>
    public static int? ParseSeconds(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        foreach (var line in output.Split('\n'))
        {
            if (double.TryParse(line.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                && double.IsFinite(seconds) && seconds > 0 && seconds < int.MaxValue / 1000.0)
            {
                return (int)Math.Round(seconds * 1000);
            }
        }

        return null;
    }

    /// <summary>La duración de la línea «Duration: HH:MM:SS.cc» de ffmpeg; <c>null</c> si no la hay.</summary>
    public static int? ParseBanner(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var match = BannerDuration().Match(output);
        if (!match.Success)
            return null;

        var hours = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var minutes = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var seconds = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        var total = ((hours * 60L + minutes) * 60 + seconds) * 1000;
        return total > 0 && total < int.MaxValue ? (int)Math.Round(total) : null;
    }

    [GeneratedRegex(@"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)")]
    private static partial Regex BannerDuration();

    // Devuelve toda la salida (estándar y de error juntas) o null si el programa no arranca o no termina a tiempo.
    private static string? Run(string program, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new System.Text.UTF8Encoding(false),
            StandardErrorEncoding = new System.Text.UTF8Encoding(false),
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return null;
        }

        try
        {
            process.StandardInput.Close();
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
                return null;

            return output.GetAwaiter().GetResult() + "\n" + errors.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            return null;
        }
        finally
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                // Ya terminó.
            }
        }
    }
}
