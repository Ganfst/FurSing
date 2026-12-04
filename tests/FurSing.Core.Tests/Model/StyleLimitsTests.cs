using FurSing.Core.Model;

namespace FurSing.Core.Tests.Model;

public class StyleLimitsTests
{
    [Theory]
    [InlineData(64, 64)]
    [InlineData(1, StyleLimits.MinFontSize)]
    [InlineData(5000, StyleLimits.MaxFontSize)]
    [InlineData(double.NaN, StyleLimits.DefaultFontSize)]
    [InlineData(double.PositiveInfinity, StyleLimits.MaxFontSize)]
    [InlineData(double.NegativeInfinity, StyleLimits.MinFontSize)]
    public void Font_size_stays_within_its_limits(double value, double expected)
    {
        Assert.Equal(expected, StyleLimits.ClampFontSize(value));
    }

    [Theory]
    [InlineData(1.2, 1.2)]
    [InlineData(0, StyleLimits.MinLineSpacing)]
    [InlineData(99, StyleLimits.MaxLineSpacing)]
    [InlineData(double.NaN, StyleLimits.DefaultLineSpacing)]
    public void Line_spacing_stays_within_its_limits(double value, double expected)
    {
        Assert.Equal(expected, StyleLimits.ClampLineSpacing(value));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, StyleLimits.MinLinesToDisplay)]
    [InlineData(-3, StyleLimits.MinLinesToDisplay)]
    [InlineData(40, StyleLimits.MaxLinesToDisplay)]
    public void Lines_to_display_stay_within_their_limits(int value, int expected)
    {
        Assert.Equal(expected, StyleLimits.ClampLinesToDisplay(value));
    }

    [Fact]
    public void Clamp_repairs_a_style_and_leaves_the_rest_alone()
    {
        var style = new KaraokeStyle
        {
            FontFamily = "Arial",
            FontSize = 0,
            LineSpacing = double.NaN,
            LinesToDisplay = 12,
            Alignment = LyricsAlignment.Right,
            Background = "fondo.png",
        };

        StyleLimits.Clamp(style);

        Assert.Equal(StyleLimits.MinFontSize, style.FontSize);
        Assert.Equal(StyleLimits.DefaultLineSpacing, style.LineSpacing);
        Assert.Equal(StyleLimits.MaxLinesToDisplay, style.LinesToDisplay);
        Assert.Equal("Arial", style.FontFamily);
        Assert.Equal(LyricsAlignment.Right, style.Alignment);
        Assert.Equal("fondo.png", style.Background);
    }

    [Fact]
    public void A_default_style_is_already_within_the_limits()
    {
        var style = new KaraokeStyle();

        StyleLimits.Clamp(style);

        Assert.Equal(StyleLimits.DefaultFontSize, style.FontSize);
        Assert.Equal(StyleLimits.DefaultLineSpacing, style.LineSpacing);
        Assert.Equal(2, style.LinesToDisplay);
    }
}
