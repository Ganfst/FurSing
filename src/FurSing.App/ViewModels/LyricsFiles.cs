using System.IO;
using FurSing.Core.Lyrics;

namespace FurSing.App.ViewModels;

/// <summary>Lectura de archivos de letra desde la interfaz.</summary>
internal static class LyricsFiles
{
    public static bool IsLyricsFile(string path) =>
        string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase);

    // Los .txt siguen yendo al editor de letra; estos traen tiempos y se importan sin pasar por él.
    private static readonly string[] SubtitleExtensions = [".srt", ".vtt", ".ass", ".ssa", ".lrc"];

    public static bool IsSubtitleFile(string path) =>
        SubtitleExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Lee el archivo detectando su codificación. Devuelve <c>false</c> si no se pudo leer.</summary>
    public static bool TryRead(string path, out string text)
    {
        try
        {
            text = LyricsTextDecoder.ReadFile(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            text = "";
            return false;
        }
    }
}
