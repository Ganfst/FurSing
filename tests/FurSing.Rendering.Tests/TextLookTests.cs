using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering.Tests;

/// <summary>Medidas puras del contorno, la sombra y el espaciado.</summary>
public class TextLookTests
{
    [Fact]
    public void Default_outline_is_todays_black_stroke_at_80_percent()
    {
        var style = new KaraokeStyle();

        Assert.Equal(new SKColor(0, 0, 0, 204), TextLook.OutlineColor(style));
        Assert.Equal(2f, TextLook.OutlineWidth(style, 21f));
        Assert.Equal(64f * 0.08f, TextLook.OutlineWidth(style, 64f));
    }

    [Fact]
    public void Outline_width_zero_means_no_outline_and_never_goes_under_two_pixels_otherwise()
    {
        Assert.Equal(0f, TextLook.OutlineWidth(new KaraokeStyle { OutlineWidth = 0 }, 100f));
        Assert.Equal(2f, TextLook.OutlineWidth(new KaraokeStyle { OutlineWidth = 1 }, 20f));
        Assert.Equal(20f, TextLook.OutlineWidth(new KaraokeStyle { OutlineWidth = 20 }, 100f), 3);
    }

    [Fact]
    public void Outline_opacity_and_color_come_from_the_style()
    {
        var style = new KaraokeStyle { OutlineColor = new RgbColor(10, 20, 30), OutlineOpacity = 100 };

        Assert.Equal(new SKColor(10, 20, 30, 255), TextLook.OutlineColor(style));
        style.OutlineOpacity = 0;
        Assert.Equal(0, TextLook.OutlineColor(style).Alpha);
    }

    [Fact]
    public void Shadow_is_off_at_offset_zero_and_scales_with_the_font_size()
    {
        Assert.Equal(0f, TextLook.ShadowOffset(new KaraokeStyle(), 100f));

        var style = new KaraokeStyle { ShadowOffset = 6, ShadowBlur = 6, ShadowOpacity = 50, ShadowColor = new RgbColor(1, 2, 3) };
        Assert.Equal(6f, TextLook.ShadowOffset(style, 100f), 3);
        Assert.Equal(12f, TextLook.ShadowOffset(style, 200f), 3);
        Assert.Equal(3f, TextLook.ShadowSigma(style, 100f), 3);
        Assert.Equal(new SKColor(1, 2, 3, 128), TextLook.ShadowColor(style));
    }

    [Fact]
    public void Letter_spacing_is_a_percentage_of_the_font_size_and_can_be_negative()
    {
        Assert.Equal(0f, TextLook.LetterSpacing(new KaraokeStyle(), 80f));
        Assert.Equal(12f, TextLook.LetterSpacing(new KaraokeStyle { LetterSpacing = 15 }, 80f), 3);
        Assert.Equal(-4f, TextLook.LetterSpacing(new KaraokeStyle { LetterSpacing = -5 }, 80f), 3);
    }

    [Fact]
    public void Word_gap_factor_is_exactly_one_by_default()
    {
        Assert.Equal(1f, TextLook.WordGapFactor(new KaraokeStyle()));
        Assert.Equal(2f, TextLook.WordGapFactor(new KaraokeStyle { WordSpacing = 200 }));
    }

    [Fact]
    public void Display_upper_cases_with_the_invariant_culture_only_when_asked()
    {
        Assert.Equal("Iris ñandú", TextLook.Display(new KaraokeStyle(), "Iris ñandú"));
        Assert.Equal("IRIS ÑANDÚ", TextLook.Display(new KaraokeStyle { TextCase = TextCase.Upper }, "Iris ñandú"));
    }
}
