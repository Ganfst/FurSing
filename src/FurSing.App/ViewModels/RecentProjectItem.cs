using System.IO;

namespace FurSing.App.ViewModels;

/// <summary>Un proyecto de la lista de recientes, listo para mostrarse.</summary>
/// <param name="Path">Ruta completa del archivo.</param>
/// <param name="Name">Nombre del archivo sin extensión.</param>
/// <param name="Folder">Ruta completa de la carpeta que lo contiene; vacío si no tiene.</param>
public sealed record RecentProjectItem(string Path, string Name, string Folder)
{
    public static RecentProjectItem FromPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return new RecentProjectItem(
            path, System.IO.Path.GetFileNameWithoutExtension(path), System.IO.Path.GetDirectoryName(path) ?? "");
    }
}
