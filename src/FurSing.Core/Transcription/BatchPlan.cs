using FurSing.Core.Persistence;

namespace FurSing.Core.Transcription;

/// <summary>Reglas del modo carpeta: qué audios se transcriben y dónde queda cada proyecto.</summary>
public static class BatchPlan
{
    /// <summary>
    /// Core no ve el disco ni conoce los formatos que abre la aplicación: quien llama pasa los archivos de la carpeta, la lista
    /// de extensiones y cómo saber si un proyecto ya existe.
    /// </summary>
    /// <param name="files">Archivos encontrados; los que no están directamente en <paramref name="folder"/> se ignoran.</param>
    /// <param name="audioExtensions">Extensiones con punto, sin distinguir mayúsculas.</param>
    /// <param name="projectExists">Dice si ya hay un archivo en la ruta del proyecto.</param>
    public static IReadOnlyList<BatchItem> Build(
        string folder, IEnumerable<string> files, IEnumerable<string> audioExtensions, Func<string, bool> projectExists)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(audioExtensions);
        ArgumentNullException.ThrowIfNull(projectExists);

        var extensions = new HashSet<string>(audioExtensions, StringComparer.OrdinalIgnoreCase);

        // Las barras, las rutas relativas y los «..» dan el mismo sitio que la ruta normal: se comparan ya normalizadas.
        var root = Path.GetFullPath(folder);
        var rootKey = TrimSeparators(root);

        var songs = files
            .Where(file => extensions.Contains(Path.GetExtension(file)))
            .Select(Path.GetFullPath)
            .Where(file => string.Equals(TrimSeparators(Path.GetDirectoryName(file) ?? string.Empty), rootKey, StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => Path.GetFileName(file), ExplorerNameComparer.Instance)
            .ToList();

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var plan = new List<BatchItem>(songs.Count);
        foreach (var audio in songs)
        {
            var stem = Path.GetFileNameWithoutExtension(audio);
            var project = Path.Combine(root, stem + ProjectFile.Extension);

            // El duplicado se omite aunque el proyecto del primero ya exista: ese proyecto es del primero.
            if (!seen.Add(stem))
                plan.Add(new BatchItem(audio, project, BatchItemState.Skipped, BatchSkipReason.DuplicateName));
            else if (projectExists(project))
                plan.Add(new BatchItem(audio, project, BatchItemState.Skipped, BatchSkipReason.ProjectExists));
            else
                plan.Add(new BatchItem(audio, project, BatchItemState.Pending, BatchSkipReason.None));
        }

        return plan;
    }

    private static string TrimSeparators(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
