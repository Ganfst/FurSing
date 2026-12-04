using System.ComponentModel;
using System.Diagnostics;
using FurSing.Core.Timing;

namespace FurSing.Media.Export;

/// <summary>
/// Exporta con un proceso ffmpeg: los fotogramas BGRA entran por la entrada estándar, el audio lo
/// lee ffmpeg del archivo original y la salida es un MP4.
/// </summary>
public sealed class FfmpegVideoExporter : IVideoExporter
{
    private const int KeptErrorLines = 20;
    private const long ProgressIntervalMs = 50;

    public async Task ExportAsync(VideoExportRequest request, FrameWriter writeFrame, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writeFrame);
        FfmpegArguments.Build(request); // Valida la petición real antes de tocar nada.
        var finalPath = Path.GetFullPath(request.OutputPath);
        var tempPath = Path.Combine(Path.GetDirectoryName(finalPath)!,
            Path.GetFileNameWithoutExtension(finalPath) + ".parcial" + Path.GetExtension(finalPath));
        var arguments = FfmpegArguments.Build(request with { OutputPath = tempPath });
        cancellationToken.ThrowIfCancellationRequested();

        var startInfo = new ProcessStartInfo(request.FfmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = new System.Text.UTF8Encoding(false),
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        var errorLines = new Queue<string>();
        string Details()
        {
            lock (errorLines)
                return string.Join(Environment.NewLine, errorLines);
        }

        using var process = new Process { StartInfo = startInfo };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
                return;
            lock (errorLines)
            {
                errorLines.Enqueue(e.Data);
                while (errorLines.Count > KeptErrorLines)
                    errorLines.Dequeue();
            }
        };

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            throw new VideoExportException("No se pudo iniciar FFmpeg.", ex.Message, ex);
        }

        var succeeded = false;
        try
        {
            process.BeginErrorReadLine();
            try
            {
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            {
                // Bajar la prioridad es opcional.
            }

            // Si se cancela mientras una escritura espera, matar el proceso la desbloquea.
            using var killOnCancel = cancellationToken.Register(() => Kill(process));

            var total = VideoFrames.Count(request.DurationMs, request.Fps);
            var pipeBroken = await Task.Run(() => WriteFrames(process, request, total, writeFrame, progress, cancellationToken), CancellationToken.None)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            process.WaitForExit(); // Vacía la lectura asíncrona de la salida de error.

            if (process.ExitCode != 0 || pipeBroken)
                throw new VideoExportException($"FFmpeg terminó con el código {process.ExitCode}.", Details());

            File.Move(tempPath, finalPath, true);
            progress?.Report(1);
            succeeded = true;
        }
        finally
        {
            if (!succeeded)
            {
                Kill(process);
                try
                {
                    process.WaitForExit();
                }
                catch (InvalidOperationException)
                {
                    // Nunca llegó a iniciarse del todo.
                }
                DeletePartial(tempPath);
            }
        }
    }

    /// <summary>Escribe todos los fotogramas. Devuelve <c>true</c> si la tubería se rompió.</summary>
    private static bool WriteFrames(Process process, VideoExportRequest request, int total, FrameWriter writeFrame,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var buffer = new byte[checked(request.Width * request.Height * 4)];
        var clock = Stopwatch.StartNew();
        var lastReport = -ProgressIntervalMs;
        try
        {
            var stream = process.StandardInput.BaseStream;
            for (var index = 0; index < total; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writeFrame(index, buffer);
                stream.Write(buffer, 0, buffer.Length);

                if (progress is not null && index + 1 < total && clock.ElapsedMilliseconds - lastReport >= ProgressIntervalMs)
                {
                    lastReport = clock.ElapsedMilliseconds;
                    progress.Report((index + 1) / (double)total);
                }
            }

            stream.Flush();
            return false;
        }
        catch (IOException)
        {
            // Si fue por cancelar, el llamador lo detecta después; si no, ffmpeg cerró la tubería.
            return true;
        }
        finally
        {
            try
            {
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // La tubería ya estaba rota.
            }
        }
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Ya había terminado.
        }
    }

    private static void DeletePartial(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Mejor esfuerzo.
        }
    }
}
