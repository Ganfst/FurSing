using System.IO;

namespace FurSing.App.ViewModels;

/// <summary>Una imagen de la lista del pase de fondos, con el nombre que se muestra y si su archivo falta.</summary>
public sealed class BackgroundImageItem(string path)
{
    public string Path { get; } = path;

    public string Name { get; } = System.IO.Path.GetFileName(path);

    /// <summary>El archivo no existe cuando se armó la lista; el proyecto lo conserva igualmente.</summary>
    public bool IsMissing { get; } = !File.Exists(path);
}
