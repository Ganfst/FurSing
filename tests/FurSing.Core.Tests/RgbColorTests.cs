using FurSing.Core.Model;

namespace FurSing.Core.Tests;

public class RgbColorTests
{
    [Theory]
    [InlineData("#FFFFFF", 255, 255, 255)]
    [InlineData("#000000", 0, 0, 0)]
    [InlineData("#FF3B30", 255, 59, 48)]
    [InlineData("#ff3b30", 255, 59, 48)]
    public void Parse_reads_hex_in_either_case(string text, byte r, byte g, byte b)
    {
        Assert.Equal(new RgbColor(r, g, b), RgbColor.Parse(text));
    }

    [Fact]
    public void ToString_writes_uppercase_hex()
    {
        Assert.Equal("#FF3B30", new RgbColor(255, 59, 48).ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rojo")]
    [InlineData("FFFFFF")]
    [InlineData("#FFF")]
    [InlineData("#FFFFFFFF")]
    [InlineData("#GGGGGG")]
    [InlineData("# FFFFF")]
    [InlineData("#-1FFFF")]
    public void TryParse_rejects_anything_but_six_hex_digits(string? text)
    {
        Assert.False(RgbColor.TryParse(text, out _));
    }

    [Fact]
    public void Parse_throws_on_invalid_text()
    {
        Assert.Throws<FormatException>(() => RgbColor.Parse("rojo"));
    }
}
