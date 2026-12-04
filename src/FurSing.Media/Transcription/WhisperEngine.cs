using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FurSing.Core.Transcription;

namespace FurSing.Media.Transcription;

/// <summary>
/// Transcribe una canción con <c>whisper-cli.exe</c> como proceso hijo: así la prioridad baja, se puede
/// cancelar matándolo y un fallo del programa no tumba la aplicación.
/// </summary>
public sealed partial class WhisperEngine : ITranscriptionEngine
{
    private const int KeptErrorLines = 12;
    private const int WriteChunkBytes = 64 * 1024;

    private const string RuntimeMessage =
        "Falta el runtime de Visual C++ 2015-2022 (x64) que necesita el programa de reconocimiento. Instálalo desde la página de Microsoft y vuelve a intentarlo.";

    private const string EngineIncompleteMessage =
        "Al programa de reconocimiento le falta alguno de sus archivos: la carpeta del motor está incompleta. Vuelve a instalar el motor de reconocimiento.";

    private readonly string _systemDirectory;

    public WhisperEngine() : this(Environment.SystemDirectory)
    {
    }

    /// <param name="systemDirectory">Dónde buscar el runtime de Visual C++; solo cambia en las pruebas.</param>
    public WhisperEngine(string systemDirectory) => _systemDirectory = systemDirectory;

    /// <summary>La mitad de los procesadores lógicos, entre 1 y 8.</summary>
    public static int RecommendedThreads => Math.Clamp(Environment.ProcessorCount / 2, 1, 8);

    public async Task<TranscriptionResult> TranscribeAsync(TranscriptionRequest request, IProgress<TranscriptionProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(request.EnginePath))
            throw new TranscriptionException(TranscriptionFailure.EngineMissing, "No se encuentra el programa de reconocimiento (whisper-cli.exe).");
        if (!File.Exists(request.ModelPath))
            throw new TranscriptionException(TranscriptionFailure.ModelMissing, "No se encuentra el modelo de reconocimiento.");
        if (Path.GetFileName(request.ModelPath).Any(c => c > ''))
            throw new TranscriptionException(TranscriptionFailure.ModelMissing,
                "El nombre del archivo del modelo tiene caracteres que no son ASCII y el programa de reconocimiento no los admite. Renómbralo con letras sin acentos ni símbolos.");
        if (!VisualCppRuntime.IsInstalled(_systemDirectory))
            throw new TranscriptionException(TranscriptionFailure.RuntimeMissing, RuntimeMessage);

        progress?.Report(new TranscriptionProgress(TranscriptionStage.PreparingAudio, 0));
        var wav = await Task.Run(() => WhisperAudio.Decode(request.AudioPath, cancellationToken), CancellationToken.None).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new TranscriptionProgress(TranscriptionStage.PreparingAudio, 1));

        // El programa se rompe con rutas fuera de ASCII (medido): trabaja en la carpeta del modelo con nombres sueltos.
        var workingDirectory = Path.GetDirectoryName(Path.GetFullPath(request.ModelPath))!;
        var outputName = "fursing-" + Guid.NewGuid().ToString("N");
        var jsonPath = Path.Combine(workingDirectory, outputName + ".json");

        var errorLines = new Queue<string>();
        string Details()
        {
            lock (errorLines)
                return string.Join(Environment.NewLine, errorLines);
        }

        using var process = new Process { StartInfo = CreateStartInfo(request, workingDirectory, outputName) };
        process.OutputDataReceived += (_, _) => { };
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

            var match = ProgressLine().Match(e.Data);
            if (match.Success && int.TryParse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var percent))
                progress?.Report(new TranscriptionProgress(TranscriptionStage.Recognising, Math.Clamp(percent, 0, 100) / 100.0));
        };

        var started = false;
        var succeeded = false;
        try
        {
            try
            {
                process.Start();
                started = true;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
            {
                throw new TranscriptionException(TranscriptionFailure.EngineFailed, "No se pudo iniciar el programa de reconocimiento.", ex.Message, ex);
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            try
            {
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            {
                // Bajar la prioridad es opcional.
            }

            // Matar el proceso también desbloquea una escritura que espera en la tubería.
            using var killOnCancel = cancellationToken.Register(() => Kill(process));
            progress?.Report(new TranscriptionProgress(TranscriptionStage.Recognising, 0));

            await Task.Run(() => WriteAudio(process, wav), CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            process.WaitForExit(); // Vacía la lectura asíncrona de la salida de error.

            if (process.ExitCode == VisualCppRuntime.DllNotFoundExitCode)
            {
                // El mismo código sale si falta el runtime o si falta una biblioteca del propio programa.
                if (!VisualCppRuntime.IsInstalled(_systemDirectory))
                    throw new TranscriptionException(TranscriptionFailure.RuntimeMissing, RuntimeMessage, Details());
                throw new TranscriptionException(TranscriptionFailure.EngineMissing, EngineIncompleteMessage, Details());
            }
            if (process.ExitCode != 0)
                throw new TranscriptionException(TranscriptionFailure.EngineFailed,
                    $"El programa de reconocimiento terminó con el código {process.ExitCode}.", Details());

            progress?.Report(new TranscriptionProgress(TranscriptionStage.ReadingResult, 0));
            var result = ReadResult(jsonPath, Details());
            progress?.Report(new TranscriptionProgress(TranscriptionStage.ReadingResult, 1));
            succeeded = true;
            return result;
        }
        finally
        {
            if (started && !succeeded)
            {
                Kill(process);
                process.WaitForExit();
            }

            DeleteQuietly(jsonPath);
        }
    }

    private static ProcessStartInfo CreateStartInfo(TranscriptionRequest request, string workingDirectory, string outputName)
    {
        var startInfo = new ProcessStartInfo(request.EnginePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            WorkingDirectory = workingDirectory,
        };

        string[] arguments =
        [
            "-m", Path.GetFileName(request.ModelPath),
            "-f", "-",
            "-l", request.Language,
            "-ojf",
            "-of", outputName,
            "-t", Math.Max(1, request.Threads).ToString(CultureInfo.InvariantCulture),
            "-nfa",
            "-dtw", request.DtwPreset,
            "-pp",
            "-mc", "0",
            "-sns",
        ];
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return startInfo;
    }

    private static void WriteAudio(Process process, byte[] wav)
    {
        try
        {
            var stream = process.StandardInput.BaseStream;
            for (var offset = 0; offset < wav.Length; offset += WriteChunkBytes)
                stream.Write(wav, offset, Math.Min(WriteChunkBytes, wav.Length - offset));

            stream.Flush();
        }
        catch (IOException)
        {
            // El programa cerró la entrada (falló o lo cancelaron): el código de salida cuenta lo que pasó.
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

    private static TranscriptionResult ReadResult(string jsonPath, string details)
    {
        string json;
        try
        {
            json = File.ReadAllText(jsonPath, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Con una opción o un idioma desconocidos sale con 0 y sin archivo.
            throw new TranscriptionException(TranscriptionFailure.NoResult, "El programa no escribió ningún resultado.", details, ex);
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("transcription", out var segments)
                || segments.ValueKind != JsonValueKind.Array)
                throw new TranscriptionException(TranscriptionFailure.NoResult, "El resultado del programa no tiene el formato esperado.", details);
        }
        catch (JsonException ex)
        {
            throw new TranscriptionException(TranscriptionFailure.NoResult, "El resultado del programa no se pudo leer.", details, ex);
        }

        return WhisperJson.Parse(json);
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

    private static void DeleteQuietly(string path)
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

    [GeneratedRegex(@"progress\s*=\s*(\d{1,3})\s*%")]
    private static partial Regex ProgressLine();
}
