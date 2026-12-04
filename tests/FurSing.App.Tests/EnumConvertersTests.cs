using System.Globalization;
using System.Windows;
using System.Windows.Data;
using FurSing.App.Converters;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

/// <summary>Los convertidores que unen los botones del riel y de las páginas con una propiedad de enumeración.</summary>
public sealed class EnumConvertersTests
{
    private static readonly EnumMatchConverter Match = new();
    private static readonly EnumVisibilityConverter Visible = new();

    [Theory]
    [InlineData(AppModule.Sync, "Sync", true)]
    [InlineData(AppModule.Sync, "Style", false)]
    public void Match_is_true_only_for_the_named_value(AppModule value, string name, bool expected) =>
        Assert.Equal(expected, Match.Convert(value, typeof(bool), name, CultureInfo.InvariantCulture));

    [Fact]
    public void Checking_a_button_writes_its_value_and_unchecking_writes_nothing()
    {
        Assert.Equal(StylePage.Effects, Match.ConvertBack(true, typeof(StylePage), "Effects", CultureInfo.InvariantCulture));
        Assert.Same(Binding.DoNothing, Match.ConvertBack(false, typeof(StylePage), "Effects", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Visibility_shows_only_the_page_of_the_selected_value()
    {
        Assert.Equal(Visibility.Visible, Visible.Convert(ScenePage.Cover, typeof(Visibility), "Cover", CultureInfo.InvariantCulture));
        Assert.Equal(Visibility.Collapsed, Visible.Convert(ScenePage.Cover, typeof(Visibility), "Background", CultureInfo.InvariantCulture));
    }
}
