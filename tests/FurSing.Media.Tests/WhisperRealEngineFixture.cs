namespace FurSing.Media.Tests;

/// <summary>
/// Copia el programa (13 archivos) y el modelo tiny a carpetas con tilde, ñ y un carácter japonés dentro de la carpeta de
/// pruebas: todas las pruebas con el programa real corren desde ahí y así prueban a la vez que esas rutas funcionan.
/// </summary>
public sealed class WhisperRealEngineFixture : IDisposable
{
    private readonly TempFolder? _folder;

    public WhisperRealEngineFixture()
    {
        if (WhisperRealFactAttribute.Root is not { } root)
            return;

        _folder = new TempFolder("real");
        var engineFolder = _folder.Combine("motor ñ é áü 日本");
        Directory.CreateDirectory(engineFolder);
        foreach (var file in Directory.GetFiles(Path.Combine(root, "a", "min")))
            File.Copy(file, Path.Combine(engineFolder, Path.GetFileName(file)));

        ModelFolder = _folder.Combine("modelos ñ é áü 日本");
        Directory.CreateDirectory(ModelFolder);
        File.Copy(Path.Combine(root, "modelos", "ggml-tiny.bin"), Path.Combine(ModelFolder, "ggml-tiny.bin"));

        Root = root;
        EngineFolder = engineFolder;
        EnginePath = Path.Combine(engineFolder, "whisper-cli.exe");
        ModelPath = Path.Combine(ModelFolder, "ggml-tiny.bin");
    }

    public string Root { get; } = "";

    public string EngineFolder { get; } = "";

    public string EnginePath { get; } = "";

    public string ModelFolder { get; } = "";

    public string ModelPath { get; } = "";

    public string Sample(string name) => Path.Combine(Root, "muestras", name);

    public string NewFolder(string name) => _folder!.Combine(name);

    public void Dispose() => _folder?.Dispose();
}
