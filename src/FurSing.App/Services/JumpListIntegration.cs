using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Shell;
using FurSing.App.Resources;

namespace FurSing.App.Services;

/// <summary>Publica los proyectos recientes en la Jump List del icono de la barra de tareas.</summary>
public sealed class JumpListIntegration : IShellIntegration
{
    // Cada llamada lleva su número: si al terminar las comprobaciones ya hay otra más nueva, esta se descarta.
    private int _generation;

    /// <summary>
    /// Las comprobaciones de existencia corren en otro hilo (una unidad de red desconectada puede tardar
    /// segundos); la Jump List solo se puede construir y aplicar en el hilo que posee la aplicación.
    /// </summary>
    public void SetRecentProjects(IReadOnlyList<string> paths)
    {
        var application = Application.Current;
        var applicationPath = Environment.ProcessPath;
        if (application is null || applicationPath is null)
            return;

        var snapshot = paths.ToArray();
        var generation = Interlocked.Increment(ref _generation);
        _ = Task.Run(() => CheckAndPublish(application, applicationPath, snapshot, generation));
    }

    private void CheckAndPublish(Application application, string applicationPath, string[] paths, int generation)
    {
        try
        {
            var existing = paths.Where(File.Exists).ToHashSet(StringComparer.Ordinal);
            if (generation != Volatile.Read(ref _generation))
                return;

            application.Dispatcher.BeginInvoke(() => Apply(application, applicationPath, paths, existing, generation));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException
            or UnauthorizedAccessException or NotSupportedException)
        {
            // La Jump List es una comodidad: nada de esto debe salir de la operación en segundo plano.
        }
    }

    private void Apply(
        Application application, string applicationPath, string[] paths, HashSet<string> existing, int generation)
    {
        if (generation != _generation)
            return;

        try
        {
            var list = new JumpList { ShowRecentCategory = false, ShowFrequentCategory = false };
            foreach (var task in CreateTasks(paths, applicationPath, existing.Contains))
                list.JumpItems.Add(task);

            JumpList.SetJumpList(application, list);
            list.Apply();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException
            or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // La Jump List es una comodidad: si el shell la rechaza, la app sigue sin ella.
        }
    }

    internal static List<JumpTask> CreateTasks(
        IReadOnlyList<string> paths, string applicationPath, Func<string, bool> fileExists)
    {
        var tasks = new List<JumpTask>();
        foreach (var path in paths)
        {
            if (!fileExists(path))
                continue;

            tasks.Add(new JumpTask
            {
                Title = Path.GetFileNameWithoutExtension(path),
                Description = path,
                ApplicationPath = applicationPath,
                IconResourcePath = applicationPath,
                IconResourceIndex = 0,
                Arguments = "\"" + path + "\"",
                CustomCategory = Strings.JumpListRecentCategory,
            });
        }

        return tasks;
    }
}
