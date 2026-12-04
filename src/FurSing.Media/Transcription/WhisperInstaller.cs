using System.IO.Compression;
using FurSing.Core.Transcription;

namespace FurSing.Media.Transcription;

/// <summary>Descarga el programa y los modelos a la carpeta local, comprobando cada archivo.</summary>
public static class WhisperInstaller
{
    // Ningún archivo del paquete pasa de unos pocos MB; un tope evita que un zip malicioso llene el disco.
    private const long MaxEntryBytes = 64L * 1024 * 1024;

    public static Task InstallEngineAsync(HttpClient client, string localFolder, IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken) =>
        InstallEngineAsync(client, localFolder, WhisperModels.Engine, progress, cancellationToken);

    /// <param name="package">Solo para pruebas; por defecto el paquete real.</param>
    /// <exception cref="DownloadException">La descarga o la extracción fallaron.</exception>
    public static async Task InstallEngineAsync(HttpClient client, string localFolder, WhisperEnginePackage package,
        IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localFolder);
        var engineRoot = Path.Combine(localFolder, "engine");
        var target = Path.Combine(engineRoot, package.Tag);
        var archivePath = Path.Combine(engineRoot, package.FileName + ".download");

        await VerifiedDownload.RunAsync(client, package.Url, archivePath, package.Bytes, package.Sha256, progress, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            Extract(archivePath, target, package);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DownloadException(DownloadFailure.Disk, "No se pudo guardar el programa de reconocimiento en el disco.", ex);
        }
        finally
        {
            // Un zip que pasó la verificación pero no sirve volvería a fallar igual: no se guarda.
            try
            {
                File.Delete(archivePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Mejor esfuerzo.
            }
        }
    }

    public static Task InstallModelAsync(HttpClient client, string localFolder, TranscriptionQuality quality,
        IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
        InstallModelAsync(client, localFolder, WhisperModels.For(quality), progress, cancellationToken);

    /// <param name="model">Solo para pruebas; por defecto el modelo real del nivel.</param>
    /// <exception cref="DownloadException">La descarga falló.</exception>
    public static Task InstallModelAsync(HttpClient client, string localFolder, WhisperModel model,
        IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localFolder);
        var destination = Path.Combine(localFolder, "models", model.FileName);
        return VerifiedDownload.RunAsync(client, model.Url, destination, model.Bytes, model.Sha256, progress, cancellationToken);
    }

    private static void Extract(string archivePath, string target, WhisperEnginePackage package)
    {
        // Se extrae a una carpeta hermana y solo se mueve a su sitio con los archivos completos: una carpeta de programa está
        // entera o no existe, nunca a medias.
        var staging = target + ".new";
        var moved = false;
        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            foreach (var entry in archive.Entries)
            {
                if (IsUnsafe(entry.FullName))
                    throw new DownloadException(DownloadFailure.BadArchive, $"El paquete trae una ruta peligrosa: {entry.FullName}.");
            }

            var entries = package.Files.Select(file => (File: file, Entry: archive.GetEntry(package.ArchiveFolder + file))).ToList();
            var missing = entries.Where(pair => pair.Entry is null).Select(pair => pair.File).ToList();
            if (missing.Count > 0)
                throw new DownloadException(DownloadFailure.MissingFile, "Al paquete le faltan archivos: " + string.Join(", ", missing) + ".");

            if (Directory.Exists(staging))
                Directory.Delete(staging, true);

            Directory.CreateDirectory(staging);
            foreach (var (file, entry) in entries)
            {
                if (entry!.Length > MaxEntryBytes)
                    throw new DownloadException(DownloadFailure.BadArchive, $"El archivo {file} del paquete es demasiado grande.");

                // El nombre sale de la lista del paquete, nunca del zip.
                var destination = Path.Combine(staging, file);
                var temporary = destination + ".tmp";
                entry.ExtractToFile(temporary, true);
                File.Move(temporary, destination, true);
            }

            if (package.Files.Any(file => !File.Exists(Path.Combine(staging, file))))
                throw new DownloadException(DownloadFailure.MissingFile, "Tras instalar el paquete faltan archivos.");

            if (Directory.Exists(target))
                Directory.Delete(target, true);

            Directory.Move(staging, target);
            moved = true;
        }
        catch (InvalidDataException ex)
        {
            throw new DownloadException(DownloadFailure.BadArchive, "El paquete descargado no es un zip válido.", ex);
        }
        finally
        {
            if (!moved)
            {
                try
                {
                    if (Directory.Exists(staging))
                        Directory.Delete(staging, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Mejor esfuerzo: la próxima instalación la borra al empezar.
                }
            }
        }
    }

    private static bool IsUnsafe(string name) =>
        name.Contains('\\') || Path.IsPathRooted(name) || name.Contains(':')
        || name.Split('/').Any(part => part == "..");
}
