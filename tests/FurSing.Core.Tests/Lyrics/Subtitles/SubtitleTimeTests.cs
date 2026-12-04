using FurSing.Core.Lyrics.Subtitles;

namespace FurSing.Core.Tests.Lyrics.Subtitles;

public sealed class SubtitleTimeTests
{
    [Theory]
    [InlineData("00:00:01,500", 1500)]
    [InlineData("00:00:01.5", 1500)]
    [InlineData("1:02.50", 62_500)]
    [InlineData("0:00:01.00", 1000)]
    [InlineData("1:02:03.004", 3_723_004)]
    [InlineData("120:30.00", 7_230_000)]
    [InlineData(" 00:01 ", 1000)]
    public void TryParse_ReadsEveryFormat(string text, int expected)
    {
        Assert.True(SubtitleTime.TryParse(text, out var ms));
        Assert.Equal(expected, ms);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1:xx")]
    [InlineData("12")]
    [InlineData("1:2:3:4")]
    [InlineData("-1:00.00")]
    [InlineData("1:00.0a")]
    [InlineData("9999999:00:00.000")]
    public void TryParse_RejectsAnythingElse(string text)
        => Assert.False(SubtitleTime.TryParse(text, out _));
}
