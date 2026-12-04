using System.ComponentModel;
using System.Diagnostics;

namespace FurSing.Media.Export;

/// <summary>Localiza ffmpeg.exe y elige el codificador H.264 disponible.</summary>
public static class FfmpegLocator
{
    private const string ExecutableName = "ffmpeg.exe";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// ffmpeg.exe junto a la aplicación (en una carpeta «ffmpeg» o junto al ejecutable) y, si no,
    /// el primero del PATH; <c>null</c> si no hay ninguno.
    /// </summary>
    public static string? Find(string appDirectory, string? pathVariable)
    {
        if (!string.IsNullOrEmpty(appDirectory))
        {
            foreach (var candidate in new[]
                     {
                         Path.Combine(appDirectory, "ffmpeg", ExecutableName),
                         Path.Combine(appDirectory, ExecutableName),
                     })
            {
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        if (string.IsNullOrWhiteSpace(pathVariable))
            return null;

        foreach (var entry in pathVariable.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var folder = entry.Trim().Trim('"');
            if (folder.Length == 0 || !Path.IsPathRooted(folder))
                continue;

            try
            {
                var candidate = Path.Combine(folder, ExecutableName);
                if (File.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }
            catch (ArgumentException)
            {
                // Entrada del PATH con caracteres no válidos: se ignora.
            }
        }

        return null;
    }

    /// <summary>
    /// «libx264» si ese ffmpeg lo incluye; si no, «h264_mf»; <c>null</c> si no tiene ninguno.
    /// Ejecuta «ffmpeg -hide_banner -encoders» sin ventana.
    /// </summary>
    public static async Task<string?> ChooseVideoEncoderAsync(string ffmpegPath, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardErrorEncoding = new System.Text.UTF8Encoding(false),
        };
        startInfo.ArgumentList.Add("-hide_banner");
        startInfo.ArgumentList.Add("-encoders");

        using var timeout = new CancellationTokenSource(ProbeTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        var token = linked.Token;
        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return null;
        }

        try
        {
            process.StandardInput.Close();
            var errors = process.StandardError.ReadToEndAsync(token);
            var output = await process.StandardOutput.ReadToEndAsync(token).ConfigureAwait(false);
            await errors.ConfigureAwait(false);
            await process.WaitForExitAsync(token).ConfigureAwait(false);

            if (HasEncoder(output, "libx264"))
                return "libx264";
            return HasEncoder(output, "h264_mf") ? "h264_mf" : null;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(true);
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
                {
                    // Ya terminó.
                }
            }
        }
    }

    private static bool HasEncoder(string listing, string name) =>
        listing.Split('\n').Any(line =>
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2 && parts[1] == name;
        });
}
