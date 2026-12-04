namespace FurSing.App.Tests;

/// <summary>Prueba que se omite, con el motivo, si la fuente no está instalada ni en la carpeta del sistema ni en la del usuario.</summary>
public sealed class InstalledFontFactAttribute : FactAttribute
{
    private readonly string _fileName;

    public InstalledFontFactAttribute(string fileName) => _fileName = fileName;

    /// <summary>Ruta de la fuente instalada, o <c>null</c> si no se encuentra.</summary>
    public static string? Find(string fileName)
    {
        string[] folders =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
        ];

        return folders
            .Where(folder => !string.IsNullOrEmpty(folder))
            .Select(folder => Path.Combine(folder, fileName))
            .FirstOrDefault(File.Exists);
    }

    public override string? Skip
    {
        get => Find(_fileName) is null ? $"Se omite: la fuente {_fileName} no está instalada en esta máquina." : base.Skip;
        set => base.Skip = value;
    }
}
