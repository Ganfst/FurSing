namespace FurSing.Rendering.Tests;

/// <summary>Reglas F1-F11 del reparto en tramos, con una función de tipografía inyectada: iguales en cualquier máquina.</summary>
public class TextRunSplitterTests
{
    // Latín 0, ideogramas 1, tailandés 2, emojis y símbolos 3, el resto nadie.
    private static int FakeFaceOf(int cp) => cp switch
    {
        < 0x250 => 0,
        >= 0x3000 and <= 0x9FFF => 1,
        >= 0xE00 and <= 0xE7F => 2,
        >= 0x2600 and <= 0x27BF => 3,
        >= 0x1F100 and <= 0x1FAFF => 3,
        _ => -1,
    };

    private static bool FakeIsColor(int face) => face == 3;

    private static IReadOnlyList<TextRun> Split(string text) => TextRunSplitter.Split(text, FakeFaceOf, FakeIsColor);

    [Fact]
    public void F1_empty_text_has_no_runs() => Assert.Empty(Split(""));

    [Theory]
    [InlineData("Hola")]
    [InlineData("mundo,")]
    [InlineData("ñandú")]
    [InlineData(" ")]
    public void F2_all_primary_text_is_one_run_with_the_same_string_instance(string text)
    {
        var runs = Split(text);

        var run = Assert.Single(runs);
        Assert.Equal(new TextRun(text, 0, false), run);
        Assert.Same(text, run.Text);
    }

    [Fact]
    public void F3_decomposed_accent_is_normalised()
    {
        var runs = Split("café");

        Assert.Equal([new TextRun("café", 0, false)], runs);
    }

    [Fact]
    public void F4_surrogate_pair_is_not_split()
    {
        var runs = Split("a\U0001F600b");

        Assert.Equal([new TextRun("a", 0, false), new TextRun("\U0001F600", 3, true), new TextRun("b", 0, false)], runs);
    }

    [Fact]
    public void F4_lone_surrogate_is_dropped()
    {
        Assert.Equal([new TextRun("ab", 0, false)], Split("a\uD83Db"));
        Assert.Empty(Split("\uDE00"));
    }

    [Fact]
    public void F5_invisible_characters_are_removed()
    {
        Assert.Equal([new TextRun("❤", 3, true)], Split("❤️"));
        Assert.Equal([new TextRun("ab", 0, false)], Split("a‍b"));
        Assert.Empty(Split("️"));
    }

    [Fact]
    public void F8_skin_tone_sequence_keeps_only_the_base() =>
        Assert.Equal([new TextRun("\U0001F44D", 3, true)], Split("\U0001F44D\U0001F3FD"));

    [Fact]
    public void F8_zwj_family_keeps_only_the_first_person() =>
        Assert.Equal([new TextRun("\U0001F468", 3, true)], Split("\U0001F468‍\U0001F469‍\U0001F467"));

    [Fact]
    public void F8_keycap_keeps_only_the_base() =>
        // La tecla 1 + FE0F + 20E3 es un solo grupo; su base es el dígito, que dibuja la principal.
        Assert.Equal([new TextRun("1", 0, false)], Split("1️⃣"));

    [Fact]
    public void F7_a_mark_is_kept_only_with_the_face_of_its_base()
    {
        var thai = "กิ";

        Assert.Equal([new TextRun(thai, 2, false)], Split(thai));
        Assert.Equal(
            [new TextRun("ก", 2, false)],
            TextRunSplitter.Split(thai, cp => cp == 0x0E34 ? -1 : FakeFaceOf(cp), FakeIsColor));
    }

    [Fact]
    public void F9_leftover_combining_acute_is_dropped() =>
        Assert.Equal([new TextRun("q", 0, false)], Split("q́"));

    [Fact]
    public void F11_adjacent_clusters_with_the_same_face_merge()
    {
        Assert.Equal([new TextRun("漢字", 1, false)], Split("漢字"));
        Assert.Equal(
            [new TextRun("a", 0, false), new TextRun("漢", 1, false), new TextRun("b", 0, false)],
            Split("a漢b"));
        Assert.Equal([new TextRun("\U0001F600", 3, true), new TextRun("\U0001F600", 3, true)], Split("\U0001F600\U0001F600"));
    }

    [Fact]
    public void F6_a_character_no_face_has_is_kept_with_the_primary_face() =>
        Assert.Equal([new TextRun("a", 0, false)], Split("a"));

    [Fact]
    public void Runs_keep_the_text_order_across_scripts()
    {
        var runs = Split("Hola漢字\U0001F600!");

        Assert.Equal(
            [
                new TextRun("Hola", 0, false),
                new TextRun("漢字", 1, false),
                new TextRun("\U0001F600", 3, true),
                new TextRun("!", 0, false),
            ],
            runs);
    }
}
