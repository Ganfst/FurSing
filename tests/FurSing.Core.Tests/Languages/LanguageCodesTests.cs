using FurSing.Core.Languages;

namespace FurSing.Core.Tests.Languages;

public class LanguageCodesTests
{
    [Fact]
    public void Normalize_null_or_empty_gives_es()
    {
        Assert.Equal(["es"], LanguageCodes.Normalize(null));
        Assert.Equal(["es"], LanguageCodes.Normalize([]));
    }

    [Theory]
    [InlineData(" EN ", "en")]
    [InlineData("xyz", "xyz")]
    [InlineData("e", "es")]
    [InlineData("engl", "es")]
    [InlineData("e1", "es")]
    [InlineData("é", "es")]
    [InlineData("", "es")]
    public void Normalize_trims_lowercases_and_drops_invalid_shapes(string input, string expected)
    {
        Assert.Equal([expected], LanguageCodes.Normalize([input]));
    }

    [Theory]
    [InlineData("pt-BR", "pt")]
    [InlineData("zh_Hant", "zh")]
    [InlineData(" EN-us ", "en")]
    [InlineData("-BR", "es")]
    [InlineData("pt-", "pt")]
    public void Normalize_keeps_the_language_part_of_a_regional_code(string input, string expected)
    {
        Assert.Equal([expected], LanguageCodes.Normalize([input]));
    }

    [Fact]
    public void Normalize_regional_variants_of_one_language_collapse()
    {
        Assert.Equal(["pt", "en"], LanguageCodes.Normalize(["pt-BR", "pt_PT", "en"]));
    }

    [Fact]
    public void Normalize_drops_nulls_and_duplicates_keeping_first_occurrence()
    {
        Assert.Equal(["fr", "en"], LanguageCodes.Normalize([null, "FR", "en", "fr", "EN"]));
    }

    [Fact]
    public void Normalize_truncates_to_three_after_dropping_invalid()
    {
        Assert.Equal(["es", "en", "fr"], LanguageCodes.Normalize(["es", "??", "en", "fr", "de"]));
    }

    [Fact]
    public void SameSet_ignores_order()
    {
        Assert.True(LanguageCodes.SameSet(["es", "en"], ["en", "es"]));
        Assert.False(LanguageCodes.SameSet(["es"], ["es", "en"]));
        Assert.False(LanguageCodes.SameSet(["es", "en"], ["es", "fr"]));
    }

    [Fact]
    public void SameSequence_respects_order()
    {
        Assert.True(LanguageCodes.SameSequence(["es", "en"], ["es", "en"]));
        Assert.False(LanguageCodes.SameSequence(["es", "en"], ["en", "es"]));
    }
}
