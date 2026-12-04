using System.Text;
using FurSing.Core.Lyrics;

namespace FurSing.Core.Tests;

public class LyricsTextDecoderTests
{
    private const string Sample = "¿Dónde estás, corazón?\r\nAño tras año, mi niña";

    [Fact]
    public void Utf8_without_bom_is_read_as_utf8()
    {
        Assert.Equal(Sample, LyricsTextDecoder.Decode(Encoding.UTF8.GetBytes(Sample)));
    }

    [Fact]
    public void Utf8_with_bom_is_read_without_the_mark()
    {
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Sample)];

        Assert.Equal(Sample, LyricsTextDecoder.Decode(bytes));
    }

    [Fact]
    public void Windows_1252_is_used_when_the_bytes_are_not_valid_utf8()
    {
        // "canción ñ" tal como lo guarda un editor antiguo de Windows: ó = F3, ñ = F1.
        byte[] bytes = [0x63, 0x61, 0x6E, 0x63, 0x69, 0xF3, 0x6E, 0x20, 0xF1];

        Assert.Equal("canción ñ", LyricsTextDecoder.Decode(bytes));
    }

    [Fact]
    public void Windows_1252_keeps_inverted_marks_and_typographic_quotes()
    {
        var windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        const string text = "¿Qué? ¡Sí! “comillas” — raya";

        Assert.Equal(text, LyricsTextDecoder.Decode(windows1252.GetBytes(text)));
    }

    [Fact]
    public void Utf16_little_endian_with_bom_is_read()
    {
        byte[] bytes = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Sample)];

        Assert.Equal(Sample, LyricsTextDecoder.Decode(bytes));
    }

    [Fact]
    public void Utf16_big_endian_with_bom_is_read()
    {
        byte[] bytes = [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(Sample)];

        Assert.Equal(Sample, LyricsTextDecoder.Decode(bytes));
    }

    [Fact]
    public void Empty_file_is_empty_text()
    {
        Assert.Equal("", LyricsTextDecoder.Decode([]));
    }

    [Fact]
    public void ReadFile_decodes_a_file_on_disk()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            File.WriteAllBytes(path, [0x61, 0xF1, 0x6F]);

            Assert.Equal("año", LyricsTextDecoder.ReadFile(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
