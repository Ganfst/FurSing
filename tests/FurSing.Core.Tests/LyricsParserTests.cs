using FurSing.Core.Lyrics;

namespace FurSing.Core.Tests;

public class LyricsParserTests
{
    [Fact]
    public void Each_line_is_a_phrase_and_words_are_split_on_whitespace()
    {
        string[][] expected = [["Hola", "mundo", "cruel"], ["segunda", "línea"]];

        Assert.Equal(expected, WordsOf("Hola   mundo\tcruel \n  segunda línea  "));
    }

    [Fact]
    public void Punctuation_stays_attached_to_its_word()
    {
        string[][] expected = [["¡Hola,", "mundo!"], ["¿Qué", "tal?"]];

        Assert.Equal(expected, WordsOf("¡Hola, mundo!\n¿Qué tal?"));
    }

    [Fact]
    public void Accents_and_enye_are_preserved()
    {
        string[][] expected = [["Canción", "del", "niño", "pingüino"]];

        Assert.Equal(expected, WordsOf("Canción del niño pingüino"));
    }

    [Fact]
    public void Non_breaking_space_separates_words()
    {
        string[][] expected = [["Hola", "mundo"]];

        Assert.Equal(expected, WordsOf("Hola mundo"));
    }

    [Theory]
    [InlineData("uno\r\ndos\r\n\r\ntres")]
    [InlineData("uno\ndos\n\ntres")]
    [InlineData("uno\rdos\r\rtres")]
    public void Windows_unix_and_old_mac_line_endings_give_the_same_result(string text)
    {
        var lines = LyricsParser.Parse(text);

        string[] expectedWords = ["uno", "dos", "tres"];
        bool[] expectedStanzaStarts = [true, false, true];
        Assert.Equal(expectedWords, lines.Select(line => Assert.Single(line.Words).Text));
        Assert.Equal(expectedStanzaStarts, lines.Select(line => line.StartsStanza));
    }

    [Fact]
    public void Blank_lines_separate_stanzas_and_are_not_phrases()
    {
        var lines = LyricsParser.Parse("\n\na\nb\n\n\n   \nc\nd\n\n");

        bool[] expectedStanzaStarts = [true, false, true, false];
        Assert.Equal(expectedStanzaStarts, lines.Select(line => line.StartsStanza));
    }

    [Fact]
    public void Standalone_sign_joins_the_previous_word()
    {
        string[][] expected = [["Na", "na -", "hey"]];

        Assert.Equal(expected, WordsOf("Na na - hey"));
    }

    [Fact]
    public void Standalone_sign_at_line_start_joins_the_next_word()
    {
        string[][] expected = [["♪ La", "la ♪"]];

        Assert.Equal(expected, WordsOf("♪ La la ♪"));
    }

    [Fact]
    public void Line_made_only_of_signs_is_kept_as_one_word()
    {
        string[][] expected = [["uno"], ["* * *"], ["dos"]];

        Assert.Equal(expected, WordsOf("uno\n* * *\ndos"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\r\n")]
    public void Text_without_words_gives_no_lines(string text)
    {
        Assert.Empty(LyricsParser.Parse(text));
    }

    [Fact]
    public void Parsed_words_are_not_synced()
    {
        var words = LyricsParser.Parse("Hola mundo\notra línea").SelectMany(line => line.Words);

        Assert.All(words, word =>
        {
            Assert.Null(word.StartMs);
            Assert.Null(word.EndMs);
        });
    }

    [Fact]
    public void ToText_writes_one_phrase_per_line_and_a_blank_line_between_stanzas()
    {
        var lines = LyricsParser.Parse("uno  dos\ntres\n\n\ncuatro");

        var expected = string.Join(Environment.NewLine, "uno dos", "tres", "", "cuatro");
        Assert.Equal(expected, LyricsParser.ToText(lines));
    }

    [Fact]
    public void ToText_of_no_lines_is_empty()
    {
        Assert.Equal("", LyricsParser.ToText([]));
    }

    [Fact]
    public void Parsing_the_text_of_parsed_lyrics_gives_the_same_lyrics()
    {
        const string text = "\n♪ La la ♪\nNa na - hey\n\n\n¡Hola,   mundo!\n* * *\n";
        var original = LyricsParser.Parse(text);

        var reparsed = LyricsParser.Parse(LyricsParser.ToText(original));

        Assert.Equal(original.Select(line => line.StartsStanza), reparsed.Select(line => line.StartsStanza));
        Assert.Equal(
            original.Select(line => line.Words.Select(word => word.Text).ToArray()),
            reparsed.Select(line => line.Words.Select(word => word.Text).ToArray()));
    }

    private static string[][] WordsOf(string text) =>
        LyricsParser.Parse(text)
            .Select(line => line.Words.Select(word => word.Text).ToArray())
            .ToArray();
}
