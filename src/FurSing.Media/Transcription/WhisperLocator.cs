using FurSing.Core.Transcription;

namespace FurSing.Media.Transcription;

/// <summary>Localiza whisper-cli.exe.</summary>
public static class WhisperLocator
{
    /// <summary>
    /// En este orden: la carpeta «whisper» junto a la aplicación, la instalada en la carpeta local
    /// (<c>engine\&lt;etiqueta&gt;</c>) y el PATH; <c>null</c> si no hay ninguna.
    /// </summary>
    public static string? Find(string appBaseDirectory, string? localFolder, string? pathVariable)
    {
        if (!string.IsNullOrEmpty(appBaseDirectory))
        {
            var beside = Path.Combine(appBaseDirectory, "whisper", WhisperModels.CliFileName);
            if (File.Exists(beside))
                return beside;
        }

        if (!string.IsNullOrEmpty(localFolder))
        {
            // Una carpeta con solo parte de los archivos no sirve: el programa fallaría al faltarle librerías.
            var folder = EngineFolder(localFolder);
            if (WhisperModels.Engine.Files.All(file => File.Exists(Path.Combine(folder, file))))
                return InstalledPath(localFolder);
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
                var candidate = Path.Combine(folder, WhisperModels.CliFileName);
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

    /// <summary>Dónde deja el instalador el programa dentro de la carpeta local.</summary>
    public static string InstalledPath(string localFolder) =>
        Path.Combine(EngineFolder(localFolder), WhisperModels.CliFileName);

    public static string EngineFolder(string localFolder) =>
        Path.Combine(localFolder, "engine", WhisperModels.Engine.Tag);
}
