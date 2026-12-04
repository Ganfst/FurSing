using FurSing.Core.Model;

namespace FurSing.Core.Tests.Model;

public class StyleModelTests
{
    [Fact]
    public void New_style_reproduces_todays_look()
    {
        var style = new KaraokeStyle();

        Assert.True(style.Bold);
        Assert.False(style.Italic);
        Assert.Equal(0, style.LetterSpacing);
        Assert.Equal(100, style.WordSpacing);
        Assert.Equal(new RgbColor(0, 0, 0), style.OutlineColor);
        Assert.Equal(80, style.OutlineOpacity);
        Assert.Equal(8, style.OutlineWidth);
        Assert.Equal(new RgbColor(0, 0, 0), style.ShadowColor);
        Assert.Equal(60, style.ShadowOpacity);
        Assert.Equal(0, style.ShadowOffset);
        Assert.Equal(0, style.ShadowBlur);
        Assert.Equal(TextCase.AsTyped, style.TextCase);
        Assert.Equal(VerticalPosition.Middle, style.VerticalPosition);
        Assert.Equal(6, style.VerticalMargin);
        Assert.Equal(PageTransition.Fade, style.PageIn);
        Assert.Equal(PageTransition.Fade, style.PageOut);
        Assert.Equal(300, style.TransitionMs);
        Assert.Equal(WordEffect.Wipe, style.WordEffect);
    }

    [Fact]
    public void New_project_has_an_enabled_title_card_with_its_defaults()
    {
        var card = new KaraokeProject().TitleCard;

        Assert.True(card.Enabled);
        Assert.True(card.ShowArtist);
        Assert.False(card.ShowAlbum);
        Assert.Equal(4000, card.DurationMs);
    }

    [Fact]
    public void Setting_a_numeric_value_clamps_it()
    {
        var style = new KaraokeStyle
        {
            LetterSpacing = -100,
            WordSpacing = 10,
            OutlineOpacity = 300,
            OutlineWidth = 50,
            ShadowOpacity = -1,
            ShadowOffset = 21,
            ShadowBlur = 99,
            VerticalMargin = 41,
            TransitionMs = 5000,
        };

        Assert.Equal(-5, style.LetterSpacing);
        Assert.Equal(50, style.WordSpacing);
        Assert.Equal(100, style.OutlineOpacity);
        Assert.Equal(20, style.OutlineWidth);
        Assert.Equal(0, style.ShadowOpacity);
        Assert.Equal(20, style.ShadowOffset);
        Assert.Equal(20, style.ShadowBlur);
        Assert.Equal(40, style.VerticalMargin);
        Assert.Equal(2000, style.TransitionMs);
        Assert.Equal(1000, new TitleCard { DurationMs = 0 }.DurationMs);
        Assert.Equal(15000, new TitleCard { DurationMs = int.MaxValue }.DurationMs);
    }

    [Fact]
    public void Not_a_number_becomes_the_default()
    {
        var style = new KaraokeStyle { LetterSpacing = double.NaN, OutlineWidth = double.NaN, WordSpacing = double.NaN };

        Assert.Equal(0, style.LetterSpacing);
        Assert.Equal(8, style.OutlineWidth);
        Assert.Equal(100, style.WordSpacing);
    }

    [Fact]
    public void Clamp_keeps_valid_values_untouched()
    {
        var style = new KaraokeStyle();
        StyleLimits.Clamp(style);

        Assert.Equal(8, style.OutlineWidth);
        Assert.Equal(300, style.TransitionMs);
    }
}
