using FurSing.Core.Persistence;

namespace FurSing.Core.Tests.Persistence;

/// <summary>Conversión de textos en nombres de archivo válidos en Windows.</summary>
public sealed class FileNamesTests
{
    [Theory]
    [InlineData("Mi canción", "Mi canción")]
    [InlineData("a<b", "a_b")]
    [InlineData("a>b", "a_b")]
    [InlineData("a:b", "a_b")]
    [InlineData("a\"b", "a_b")]
    [InlineData("a/b", "a_b")]
    [InlineData("a\\b", "a_b")]
    [InlineData("a|b", "a_b")]
    [InlineData("a?b", "a_b")]
    [InlineData("a*b", "a_b")]
    [InlineData("a\u0001b", "a_b")]
    [InlineData("a\u001Fb", "a_b")]
    [InlineData("a\tb", "a_b")]
    [InlineData("a\nb", "a_b")]
    [InlineData("<>:\"/\\|?*", "_________")]
    public void Invalid_and_control_characters_become_underscores(string name, string expected)
    {
        Assert.Equal(expected, FileNames.Sanitize(name));
    }

    [Theory]
    [InlineData("a   b", "a b")]
    [InlineData("a   b", "a b")]
    [InlineData("a    b    c", "a b c")]
    [InlineData("  a  ", "a")]
    [InlineData("...a...", "a")]
    [InlineData(" . a . ", "a")]
    [InlineData("a.b", "a.b")]
    [InlineData("a..", "a")]
    [InlineData("a . b", "a . b")]
    public void White_space_collapses_and_spaces_and_dots_are_trimmed_at_the_ends(string name, string expected)
    {
        Assert.Equal(expected, FileNames.Sanitize(name));
    }

    [Fact]
    public void Printable_unicode_is_kept()
    {
        Assert.Equal("Ñandú ¡Adiós! 歌", FileNames.Sanitize("Ñandú ¡Adiós! 歌"));
    }

    [Fact]
    public void The_result_is_cut_to_120_characters_and_trimmed_again()
    {
        Assert.Equal(new string('a', 120), FileNames.Sanitize(new string('a', 300)));
        Assert.Equal(new string('a', 119), FileNames.Sanitize(new string('a', 119) + " " + new string('b', 50)));
        Assert.Equal(new string('a', 119), FileNames.Sanitize(new string('a', 119) + "." + new string('b', 50)));
        Assert.Equal(120, FileNames.Sanitize(new string('a', 120)).Length);
    }

    [Fact]
    public void Cutting_never_splits_a_surrogate_pair()
    {
        var name = new string('a', 119) + "😀" + "bbb";

        var result = FileNames.Sanitize(name);

        Assert.Equal(new string('a', 119), result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("...")]
    [InlineData(" . . ")]
    public void An_empty_result_uses_the_fallback(string name)
    {
        Assert.Equal("proyecto", FileNames.Sanitize(name));
        Assert.Equal("otro", FileNames.Sanitize(name, "otro"));
    }

    [Fact]
    public void Characters_replaced_by_underscores_are_not_empty()
    {
        Assert.Equal("_", FileNames.Sanitize("?"));
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("con", "_con")]
    [InlineData("Prn", "_Prn")]
    [InlineData("AUX", "_AUX")]
    [InlineData("NUL", "_NUL")]
    [InlineData("COM1", "_COM1")]
    [InlineData("com9", "_com9")]
    [InlineData("LPT1", "_LPT1")]
    [InlineData("lpt9", "_lpt9")]
    [InlineData("CON.txt", "_CON.txt")]
    [InlineData("nul.tar.gz", "_nul.tar.gz")]
    [InlineData("COM3.backup", "_COM3.backup")]
    [InlineData("COM¹", "_COM¹")]
    [InlineData("com²", "_com²")]
    [InlineData("LPT³.log", "_LPT³.log")]
    [InlineData("CON .txt", "_CON .txt")]
    [InlineData("nul  .tar.gz", "_nul .tar.gz")]
    public void Reserved_device_names_get_an_underscore_prefix(string name, string expected)
    {
        Assert.Equal(expected, FileNames.Sanitize(name));
    }

    [Theory]
    [InlineData("COM0")]
    [InlineData("COM10")]
    [InlineData("CONfeti")]
    [InlineData("COM¹²")]
    [InlineData("LPT0")]
    [InlineData("CONSOLE")]
    [InlineData("AUXILIAR")]
    [InlineData("mi CON")]
    [InlineData("NULL")]
    [InlineData("COM")]
    public void Names_that_only_look_like_reserved_names_are_kept(string name)
    {
        Assert.Equal(name, FileNames.Sanitize(name));
    }

    [Fact]
    public void A_reserved_name_produced_by_the_fallback_is_prefixed_too()
    {
        Assert.Equal("_nul", FileNames.Sanitize("", "nul"));
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => FileNames.Sanitize(null!));
        Assert.Throws<ArgumentNullException>(() => FileNames.Sanitize("a", null!));
    }
}
