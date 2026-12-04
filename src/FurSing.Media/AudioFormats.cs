namespace FurSing.Media;

/// <summary>Formatos de audio que FurSing acepta. Todos los decodifica Media Foundation.</summary>
public static class AudioFormats
{
    public static IReadOnlyList<string> Extensions { get; } = [".mp3", ".wav", ".m4a", ".aac", ".flac"];

    public static bool IsSupported(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
