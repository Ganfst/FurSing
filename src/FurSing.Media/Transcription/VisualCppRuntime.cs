namespace FurSing.Media.Transcription;

/// <summary>Comprueba el runtime de Visual C++ 2015-2022 (x64) que necesita el programa de reconocimiento.</summary>
public static class VisualCppRuntime
{
    /// <summary>Las bibliotecas que importan <c>whisper-cli.exe</c> y las suyas (OpenMP incluida).</summary>
    public static IReadOnlyList<string> RequiredFiles { get; } =
        ["MSVCP140.dll", "VCRUNTIME140.dll", "VCRUNTIME140_1.dll", "VCOMP140.dll"];

    /// <summary>Código de salida de Windows cuando no encuentra una biblioteca al arrancar (STATUS_DLL_NOT_FOUND).</summary>
    public const int DllNotFoundExitCode = unchecked((int)0xC0000135);

    public static bool IsInstalled() => IsInstalled(Environment.SystemDirectory);

    /// <summary>Se le da la carpeta donde buscar para poder probarla sin tocar el sistema.</summary>
    public static bool IsInstalled(string systemDirectory) =>
        !string.IsNullOrEmpty(systemDirectory)
        && RequiredFiles.All(file => File.Exists(Path.Combine(systemDirectory, file)));
}
