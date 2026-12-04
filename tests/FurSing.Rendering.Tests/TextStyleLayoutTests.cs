using FurSing.Core.Model;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Diseño con espaciado entre palabras, mayúsculas y posición vertical; medida falsa de medio tamaño por carácter.</summary>
public class TextStyleLayoutTests
{
    private static FrameLayout Layout(
        IReadOnlyList<LyricLine> lines, KaraokeStyle style, int pageIndex = 0, Func<string, float, float>? measure = null)
    {
        var pages = LyricPager.BuildPages(lines, style.LinesToDisplay);
        return FrameLayout.Compute(pages[pageIndex], lines, style, 1920, 1080, measure ?? FakeMeasure);
    }

    private static float Gap(FrameLayout layout, int word)
    {
        var words = layout.Lines[0].Words;
        return words[word + 1].X - (words[word].X + words[word].Width);
    }

    [Fact]
    public void Word_spacing_scales_the_fonts_own_space()
    {
        var normal = Layout(SongE1(), new KaraokeStyle());
        var wide = Layout(SongE1(), new KaraokeStyle { WordSpacing = 200 });
        var narrow = Layout(SongE1(), new KaraokeStyle { WordSpacing = 50 });

        var space = FakeMeasure(" ", 64f);
        Assert.Equal(space, Gap(normal, 0), 3);
        Assert.Equal(space * 2, Gap(wide, 0), 3);
        Assert.Equal(space * 2, Gap(wide, 1), 3);
        Assert.Equal(space / 2, Gap(narrow, 0), 3);
    }

    [Fact]
    public void Word_spacing_keeps_the_line_centered()
    {
        var layout = Layout(SongE1(), new KaraokeStyle { WordSpacing = 300 });

        var words = layout.Lines[0].Words;
        var left = words[0].X;
        var right = words[^1].X + words[^1].Width;
        Assert.Equal(1920f, left + right, 2);
    }

    [Fact]
    public void Word_spacing_counts_toward_the_shrink_to_fit()
    {
        var lines = new List<LyricLine> { Line(true, Word("aaaaaaaaaaaaaaaaaaaa", 0, 500), Word("bbbbbbbbbbbbbbbbbbbb", 500, 1000)) };

        var normal = Layout(lines, new KaraokeStyle { FontSize = 200 });
        var wide = Layout(lines, new KaraokeStyle { FontSize = 200, WordSpacing = 300 });

        Assert.True(wide.FontSize < normal.FontSize);
    }

    [Fact]
    public void Upper_case_lays_out_the_capitals_and_leaves_the_lyrics_alone()
    {
        var lines = SongE1();
        float Measure(string text, float size) => text.Sum(c => char.IsUpper(c) ? size : size / 2);

        var plain = Layout(lines, new KaraokeStyle(), measure: Measure);
        var upper = Layout(lines, new KaraokeStyle { TextCase = TextCase.Upper }, measure: Measure);

        Assert.Equal("Hola", plain.Lines[0].Words[0].Text);
        Assert.Equal("HOLA", upper.Lines[0].Words[0].Text);
        Assert.Equal("Hola", lines[0].Words[0].Text);
        Assert.True(upper.Lines[0].Words[0].Width > plain.Lines[0].Words[0].Width);
    }

    [Fact]
    public void Top_puts_the_block_at_the_margin_whatever_the_page_has()
    {
        var style = new KaraokeStyle { VerticalPosition = VerticalPosition.Top, VerticalMargin = 10 };

        Assert.Equal(108f, Layout(SongE1(), style).Lines[0].RowTop, 3);
        Assert.Equal(108f, Layout(SongE1(), style, pageIndex: 1).Lines[0].RowTop, 3);
    }

    [Fact]
    public void Bottom_puts_the_last_row_at_the_margin_from_the_bottom_edge()
    {
        var style = new KaraokeStyle { VerticalPosition = VerticalPosition.Bottom, VerticalMargin = 10 };

        var two = Layout(SongE1(), style);
        var one = Layout(SongE1(), style, pageIndex: 1);

        Assert.Equal(1080 - 108f, two.Lines[^1].RowTop + two.Lines[^1].RowHeight, 3);
        Assert.Equal(1080 - 108f, one.Lines[^1].RowTop + one.Lines[^1].RowHeight, 3);
    }

    [Fact]
    public void Middle_ignores_the_vertical_margin()
    {
        var a = Layout(SongE1(), new KaraokeStyle { VerticalMargin = 0 });
        var b = Layout(SongE1(), new KaraokeStyle { VerticalMargin = 40 });

        Assert.Equal(a.Lines[0].RowTop, b.Lines[0].RowTop);
    }

    [Theory]
    [InlineData(VerticalPosition.Top)]
    [InlineData(VerticalPosition.Bottom)]
    public void The_block_never_leaves_the_frame(VerticalPosition position)
    {
        var lines = new List<LyricLine>();
        for (var i = 0; i < 4; i++)
            lines.Add(Line(false, Word("x", i * 1000, i * 1000 + 500)));
        var style = new KaraokeStyle
        {
            FontSize = 200, LineSpacing = 3.0, LinesToDisplay = 4, VerticalPosition = position, VerticalMargin = 40,
        };

        var layout = Layout(lines, style);

        Assert.All(layout.Lines, l =>
        {
            Assert.True(l.RowTop >= -0.001f);
            Assert.True(l.RowTop + l.RowHeight <= 1080 + 0.01);
        });
    }
}
