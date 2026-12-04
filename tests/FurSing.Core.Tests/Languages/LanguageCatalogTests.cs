using FurSing.Core.Languages;

namespace FurSing.Core.Tests.Languages;

public class LanguageCatalogTests
{
    private static readonly string[] DetectableCodes =
        ["es", "en", "pt", "fr", "it", "de", "ja", "ko", "zh", "ru", "uk", "ar", "he", "el", "th", "hi"];

    [Fact]
    public void Codes_has_24_distinct_codes_with_spanish_and_english_first()
    {
        Assert.Equal(24, LanguageCatalog.Codes.Count);
        Assert.Equal(24, LanguageCatalog.Codes.Distinct().Count());
        Assert.Equal(["es", "en"], LanguageCatalog.Codes.Take(2));
    }

    [Fact]
    public void Codes_contains_every_code_the_detector_can_return_and_the_manual_ones()
    {
        Assert.All(DetectableCodes, code => Assert.Contains(code, LanguageCatalog.Codes));
        Assert.All(["ca", "id", "nl", "pl", "ro", "sv", "tr", "vi"], code => Assert.Contains(code, LanguageCatalog.Codes));
    }

    [Fact]
    public void Codes_are_valid_for_Normalize()
    {
        Assert.All(LanguageCatalog.Codes, code => Assert.Equal([code], LanguageCodes.Normalize([code])));
    }
}
