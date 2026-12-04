namespace FurSing.Rendering.Tests;

/// <summary>Etiquetas de idioma para Skia; el orden se fijó con una sonda sobre el gestor de fuentes de Windows 11.</summary>
public class FontHintsTests
{
    [Fact]
    public void Without_languages_there_are_no_hints() => Assert.Empty(FontHints.For([]));

    [Fact]
    public void Latin_languages_keep_their_order() =>
        Assert.Equal(["es", "en"], FontHints.For(["es", "en"]));

    [Fact]
    public void Chinese_becomes_zh_CN_because_plain_zh_does_not_pick_the_chinese_font() =>
        Assert.Equal(["zh-CN"], FontHints.For(["zh"]));

    [Fact]
    public void The_first_cjk_language_goes_last_because_Skia_obeys_the_last_tag()
    {
        Assert.Equal(["es", "ja"], FontHints.For(["ja", "es"]));
        Assert.Equal(["es", "ko"], FontHints.For(["ko", "es"]));
        Assert.Equal(["es", "en", "zh-CN"], FontHints.For(["es", "zh", "en"]));
    }

    [Fact]
    public void Only_the_first_cjk_language_decides_and_the_others_keep_their_order()
    {
        Assert.Equal(["ko", "ja"], FontHints.For(["ja", "ko"]));
        Assert.Equal(["ja", "es", "zh-CN"], FontHints.For(["zh", "ja", "es"]));
    }

    [Fact]
    public void Blank_entries_and_duplicates_are_ignored() =>
        Assert.Equal(["es", "ja"], FontHints.For(["es", " ", "ES", "ja", "ja"]));
}
