using System.Text;

namespace FurSing.Core.Lyrics;

/// <summary>Convierte los bytes de un archivo de letra en texto, detectando su codificación.</summary>
public static class LyricsTextDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    private static ReadOnlySpan<byte> Utf16LittleEndianBom => [0xFF, 0xFE];

    private static ReadOnlySpan<byte> Utf16BigEndianBom => [0xFE, 0xFF];

    /// <summary>
    /// Orden de detección: marca BOM, UTF-8 estricto y, si los bytes no son UTF-8 válido, Windows-1252,
    /// que es lo que escriben muchos editores antiguos de Windows en español.
    /// </summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Utf8Bom))
            return Encoding.UTF8.GetString(bytes[Utf8Bom.Length..]);

        if (bytes.StartsWith(Utf16LittleEndianBom))
            return Encoding.Unicode.GetString(bytes[Utf16LittleEndianBom.Length..]);

        if (bytes.StartsWith(Utf16BigEndianBom))
            return Encoding.BigEndianUnicode.GetString(bytes[Utf16BigEndianBom.Length..]);

        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Windows1252.GetString(bytes);
        }
    }

    public static string ReadFile(string path) => Decode(File.ReadAllBytes(path));
}
