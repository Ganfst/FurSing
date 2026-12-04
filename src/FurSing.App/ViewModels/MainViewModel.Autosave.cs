using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Threading;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    private const string AutosavePrefix = "autosave-";

    private static readonly TimeSpan AutosaveInterval = TimeSpan.FromSeconds(60);

    private readonly string _autosaveId = Guid.NewGuid().ToString("N");

    // Se crea al fijar la carpeta: sin carpeta no hace falta, y así los tests que no la usan no tocan el despachador.
    private DispatcherTimer? _autosaveTimer;
    private string? _autosaveFolder;

    /// <summary>Carpeta de las copias de seguridad. <c>null</c> desactiva el autoguardado y la recuperación. La fija quien crea el viewmodel.</summary>
    public string? AutosaveFolder
    {
        get => _autosaveFolder;
        set
        {
            _autosaveFolder = value;
            if (value is null || _disposed)
            {
                _autosaveTimer?.Stop();
                return;
            }

            if (_autosaveTimer is null)
            {
                _autosaveTimer = new DispatcherTimer { Interval = AutosaveInterval };
                _autosaveTimer.Tick += (_, _) => AutosaveNow();
            }

            _autosaveTimer.Start();
        }
    }

    /// <summary>Decide si un proceso de FurSing con ese identificador sigue vivo. Los tests lo sustituyen.</summary>
    internal Func<int, bool> IsAutosaveOwnerRunning { get; set; } = IsFurSingProcessRunning;

    /// <summary>Estado del temporizador de autoguardado, para los tests.</summary>
    internal bool IsAutosaveTimerRunning => _autosaveTimer?.IsEnabled ?? false;

    // Copia recuperada cuyo contenido aún no está protegido por los archivos propios: se borra cuando lo esté.
    private Backup? _adoptedBackup;

    internal string OwnProjectPath => Path.Combine(_autosaveFolder!, $"{AutosavePrefix}{_autosaveId}{ProjectFile.Extension}");

    internal string OwnSidecarPath => Path.Combine(_autosaveFolder!, $"{AutosavePrefix}{_autosaveId}.json");

    /// <summary>
    /// Escribe la copia de seguridad si hay algo que proteger. Nunca avisa ni toca el documento: es
    /// un trabajo de fondo y un fallo aquí no debe molestar a quien está trabajando.
    /// </summary>
    internal void AutosaveNow() => TryAutosave();

    /// <summary>Devuelve <c>true</c> solo si los dos archivos propios quedaron escritos.</summary>
    private bool TryAutosave()
    {
        if (_autosaveFolder is not { } folder || !_document.IsDirty || IsSyncing || IsExporting)
            return false;

        try
        {
            Directory.CreateDirectory(folder);

            // Primero el sidecar: una copia sin él se ofrece como sin título, y un sidecar sin copia es basura.
            AutosaveSidecar.Create(_document.FilePath).Write(OwnSidecarPath);
            ProjectFile.Save(_document.Project, OwnProjectPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or InvalidOperationException)
        {
            // Se vuelve a intentar en el siguiente ciclo.
            return false;
        }

        DeleteAdoptedBackup();
        return true;
    }

    private void DeleteAdoptedBackup()
    {
        if (_adoptedBackup is not { } adopted)
            return;

        _adoptedBackup = null;
        if (_autosaveFolder is { } folder)
            DeleteBackupFiles(folder, adopted.Id);
    }

    private void DeleteOwnAutosaveFiles()
    {
        if (_autosaveFolder is not { } folder)
            return;

        DeleteBackupFiles(folder, _autosaveId);
        DeleteAdoptedBackup();
    }

    /// <summary>
    /// Borra todo lo de una copia, también los temporales de una escritura interrumpida. El proyecto va
    /// primero: sin él, el sidecar restante es basura que se limpia sola.
    /// </summary>
    private static void DeleteBackupFiles(string folder, string id)
    {
        string[] paths;
        try
        {
            paths = Directory.GetFiles(folder, $"{AutosavePrefix}{id}.*");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var path in paths.OrderBy(path => string.Equals(Path.GetExtension(path), ProjectFile.Extension,
                                     StringComparison.OrdinalIgnoreCase) ? 0 : 1))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Una copia que no se puede borrar se ofrecerá de nuevo en el próximo arranque.
            }
        }
    }

    /// <summary>
    /// Ofrece recuperar las copias de seguridad que dejó un FurSing que no se cerró bien, la más
    /// reciente primero. Devuelve <c>true</c> si el usuario aceptó una. Con <paramref name="openingProjectPath"/>
    /// solo se consideran las copias de ese archivo; las demás esperan al próximo arranque.
    /// </summary>
    internal async Task<bool> OfferRecoveryAsync(string? openingProjectPath = null)
    {
        if (_autosaveFolder is not { } folder
            || !Directory.Exists(folder)
            || _document.IsDirty
            || _document.FilePath is not null
            || IsSyncing)
        {
            return false;
        }

        var backups = CollectBackups(folder, openingProjectPath);
        foreach (var backup in backups.OrderByDescending(item => item.SavedAtUtc))
        {
            var name = backup.OriginalPath is null
                ? Strings.UntitledProject
                : Path.GetFileNameWithoutExtension(backup.OriginalPath);
            var when = backup.SavedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

            if (!_dialogs.Confirm(string.Format(Strings.RecoverPrompt, name, when)))
            {
                DeleteBackupFiles(folder, backup.Id);
                continue;
            }

            var loaded = await LoadProjectAsync(backup.Project, backup.OriginalPath ?? backup.ProjectPath,
                backup.OriginalPath, recovered: true);
            if (!loaded)
                return true;

            // La copia solo se borra cuando los archivos propios ya protegen el contenido; si no pudieron
            // escribirse, queda adoptada hasta que un autoguardado o un borrado propio la releve.
            if (TryAutosave())
                DeleteBackupFiles(folder, backup.Id);
            else
                _adoptedBackup = backup;
            return true;
        }

        return false;
    }

    private List<Backup> CollectBackups(string folder, string? openingProjectPath)
    {
        var projectFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sidecarFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder, $"{AutosavePrefix}*"))
            {
                var fileName = Path.GetFileName(path);
                var extension = Path.GetExtension(fileName);
                var id = Path.GetFileNameWithoutExtension(fileName)[AutosavePrefix.Length..];
                if (string.Equals(extension, ProjectFile.Extension, StringComparison.OrdinalIgnoreCase))
                    projectFiles[id] = path;
                else if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase))
                    sidecarFiles[id] = path;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var backups = new List<Backup>();
        foreach (var id in projectFiles.Keys.Union(sidecarFiles.Keys, StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(id, _autosaveId, StringComparison.OrdinalIgnoreCase))
                continue;

            var sidecarPath = sidecarFiles.GetValueOrDefault(id) ?? Path.Combine(folder, $"{AutosavePrefix}{id}.json");
            var sidecar = sidecarFiles.ContainsKey(id) ? AutosaveSidecar.TryRead(sidecarPath) : null;
            if (sidecar is not null && IsAutosaveOwnerRunning(sidecar.ProcessId))
                continue;

            if (!projectFiles.TryGetValue(id, out var projectPath))
            {
                DeleteBackupFiles(folder, id);
                continue;
            }

            var originalPath = sidecar?.OriginalPath;
            if (openingProjectPath is not null && !IsSameFile(originalPath, openingProjectPath))
                continue;

            KaraokeProject project;
            DateTime savedAtUtc;
            try
            {
                project = ProjectFile.Load(projectPath);
                savedAtUtc = sidecar?.SavedAtUtc ?? File.GetLastWriteTimeUtc(projectPath);
            }
            catch (Exception ex) when (ex is ProjectFormatException or IOException or UnauthorizedAccessException)
            {
                DeleteBackupFiles(folder, id);
                continue;
            }

            backups.Add(new Backup(id, projectPath, project, originalPath, savedAtUtc));
        }

        return backups;
    }

    private static bool IsSameFile(string? first, string second)
    {
        if (first is null)
            return false;

        try
        {
            return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return false;
        }
    }

    private static bool IsFurSingProcessRunning(int processId)
    {
        try
        {
            using var owner = Process.GetProcessById(processId);
            using var current = Process.GetCurrentProcess();
            return string.Equals(owner.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception
                                       or NotSupportedException)
        {
            // Sin poder averiguarlo se trata como muerto: peor sería no ofrecer nunca la copia.
            return false;
        }
    }

    /// <summary>
    /// Arranque de la aplicación, cuando la ventana ya se dibujó: una copia recuperada gana sobre los
    /// archivos recibidos; si no hay ninguna, se abren estos.
    /// </summary>
    public async Task StartAsync(IReadOnlyList<string> startupFiles)
    {
        var project = startupFiles.FirstOrDefault(IsProjectFile);
        if (await OfferRecoveryAsync(project))
            return;

        if (startupFiles.Count > 0)
            await OpenFilesAsync(startupFiles);
    }

    private sealed record Backup(
        string Id,
        string ProjectPath,
        KaraokeProject Project,
        string? OriginalPath,
        DateTime SavedAtUtc);
}
