using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FurSing.App.Services;
using FurSing.Core.Settings;

namespace FurSing.App.Tests;

/// <summary>El tema de la marca se comprueba leyendo sus diccionarios como XML: ningún test crea la aplicación ni una ventana.</summary>
public sealed partial class BrandThemeTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string ThemesFolder([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", "..", "src", "FurSing.App", "Themes"));

    private static HashSet<string> Keys(string file) =>
        [.. XDocument.Load(Path.Combine(ThemesFolder(), file)).Root!.Elements()
            .Select(element => (string?)element.Attribute(Xaml + "Key"))
            .OfType<string>()];

    [GeneratedRegex(@"\{DynamicResource\s+(?<key>[^\s}]+)\s*\}")]
    private static partial Regex DynamicReference();

    [Fact]
    public void The_dark_and_light_dictionaries_define_exactly_the_same_keys()
    {
        var dark = Keys("Brand.Dark.xaml");
        var light = Keys("Brand.Light.xaml");

        Assert.NotEmpty(dark);
        Assert.Empty(dark.Except(light));
        Assert.Empty(light.Except(dark));
    }

    [Fact]
    public void The_shared_dictionary_only_uses_brand_colours_that_both_themes_define()
    {
        var shared = Keys("Brand.Shared.xaml");
        var dark = Keys("Brand.Dark.xaml");
        var text = File.ReadAllText(Path.Combine(ThemesFolder(), "Brand.Shared.xaml"));

        // Un nombre mal escrito no falla: el elemento se queda sin color y nadie se entera.
        var missing = DynamicReference().Matches(text)
            .Select(match => match.Groups["key"].Value)
            .Where(key => !dark.Contains(key) && !shared.Contains(key))
            .Distinct()
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void The_shared_dictionary_does_not_define_colours()
    {
        // Lo que es del tema vive en Dark y Light; en Shared un color no cambiaría con el tema.
        var document = XDocument.Load(Path.Combine(ThemesFolder(), "Brand.Shared.xaml"));

        Assert.DoesNotContain(document.Root!.Elements(), element => element.Name.LocalName is "SolidColorBrush" or "LinearGradientBrush" or "Color");
    }

    [Fact]
    public void The_dictionaries_override_the_accent_that_Fluent_takes_from_Windows()
    {
        var dark = Keys("Brand.Dark.xaml");

        Assert.Contains("SystemAccentColor", dark);
        Assert.Contains("AccentFillColorDefaultBrush", dark);
        Assert.Contains("TextFillColorPrimaryBrush", dark);
        Assert.Contains("ApplicationBackgroundBrush", dark);
    }

    [Theory]
    [InlineData("dark", false, true)]
    [InlineData("dark", true, true)]
    [InlineData("light", false, false)]
    [InlineData("light", true, false)]
    [InlineData("system", true, false)]
    [InlineData("system", false, true)]
    [InlineData("unknown", true, false)]
    [InlineData("unknown", false, true)]
    public void IsDark_resolves_the_chosen_theme_and_follows_Windows_only_for_system(string theme, bool systemUsesLight, bool expected)
    {
        Assert.Equal(expected, BrandTheme.IsDark(theme, systemUsesLight));
        Assert.Contains(AppThemes.Normalize(theme), AppThemes.All);
    }
}
