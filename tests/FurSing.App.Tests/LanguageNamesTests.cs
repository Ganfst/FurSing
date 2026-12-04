using FurSing.App.Resources;
using FurSing.App.ViewModels;
using FurSing.Core.Languages;

namespace FurSing.App.Tests;

public sealed class LanguageNamesTests
{
    [Theory]
    [InlineData("Español e Inglés", "Español", "Inglés")]
    [InlineData("Inglés y Español", "Inglés", "Español")]
    [InlineData("Español e Italiano", "Español", "Italiano")]
    [InlineData("Español e Hindi", "Español", "Hindi")]
    [InlineData("Español y Hebreo", "Español", "Hebreo")]
    [InlineData("Español, Inglés e Indonesio", "Español", "Inglés", "Indonesio")]
    [InlineData("Español, Inglés y Francés", "Español", "Inglés", "Francés")]
    [InlineData("Español, Inglés e Ídish", "Español", "Inglés", "Ídish")]
    public void Join_uses_the_conjunction_that_fits_the_last_name(string expected, params string[] names) =>
        Assert.Equal(expected, LanguageNames.Join(names));

    [Fact]
    public void Join_of_one_name_is_the_name_and_of_none_is_empty()
    {
        Assert.Equal("Español", LanguageNames.Join(["Español"]));
        Assert.Equal("", LanguageNames.Join([]));
    }

    [Fact]
    public void Every_catalog_code_has_a_spanish_name_of_its_own()
    {
        var names = LanguageCatalog.Codes.Select(LanguageNames.NameOf).ToList();

        Assert.Equal(24, names.Distinct().Count());
        Assert.All(names, name => Assert.DoesNotContain("Otro idioma", name));
        Assert.Equal("Español", LanguageNames.NameOf("es"));
        Assert.Equal("Inglés", LanguageNames.NameOf("en"));
    }

    [Fact]
    public void A_code_outside_the_catalog_shows_the_code_in_upper_case()
    {
        Assert.Equal(string.Format(Strings.LanguageOther, "XX"), LanguageNames.NameOf("xx"));
        Assert.Equal("Otro idioma (XX)", LanguageNames.NameOf("xx"));
    }
}
