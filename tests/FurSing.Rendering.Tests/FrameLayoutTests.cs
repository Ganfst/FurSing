using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>
/// Reglas L1-L5 con una medida falsa: cada carácter (espacio incluido) mide la mitad del tamaño de fuente.
/// Con el estilo predeterminado y 1920×1080: tamaño 64, fila 76,8, margen 115,2, ancho útil 1689,6.
/// </summary>
public class FrameLayoutTests
{
    private static FrameLayout Layout(
        IReadOnlyList<LyricLine> lines, KaraokeStyle style, int width = 1920, int height = 1080, int pageIndex = 0)
    {
        var pages = LyricPager.BuildPages(lines, style.LinesToDisplay);
        return FrameLayout.Compute(pages[pageIndex], lines, style, width, height, FakeMeasure);
    }

    [Fact]
    public void Extreme_style_keeps_every_row_inside_the_frame()
    {
        var style = new KaraokeStyle { FontSize = 200, LineSpacing = 3.0, LinesToDisplay = 4 };
        var lines = new List<LyricLine>();
        for (var i = 0; i < 4; i++)
            lines.Add(Line(false, Word("x", i * 1000, i * 1000 + 500)));

        var layout = Layout(lines, style);

        Assert.All(layout.Lines, l =>
        {
            Assert.True(l.RowTop >= 0);
            Assert.True(l.RowTop + l.RowHeight <= 1080 + 0.01);
        });
        Assert.True(4 * layout.Lines[0].RowHeight <= 0.9 * 1080 + 0.01);
    }

    [Fact]
    public void L1_lengths_scale_with_the_frame_height()
    {
        var full = Layout(SongE1(), new KaraokeStyle());
        var half = Layout(SongE1(), new KaraokeStyle(), 960, 540);

        Assert.Equal(64f, full.FontSize, 3);
        Assert.Equal(32f, half.FontSize, 3);
        Assert.Equal(full.Lines[0].RowHeight / 2, half.Lines[0].RowHeight, 3);
        Assert.Equal(full.Lines[0].RowTop / 2, half.Lines[0].RowTop, 3);
        Assert.Equal(full.Lines[0].Words[1].X / 2, half.Lines[0].Words[1].X, 3);
    }

    [Fact]
    public void L2_rows_are_font_size_times_spacing_and_the_block_is_centered_vertically()
    {
        var layout = Layout(SongE1(), new KaraokeStyle());

        var rowHeight = 64f * 1.2f;
        var top = (1080 - 2 * rowHeight) / 2f;
        Assert.Equal(rowHeight, layout.Lines[0].RowHeight, 3);
        Assert.Equal(top, layout.Lines[0].RowTop, 3);
        Assert.Equal(top + rowHeight, layout.Lines[1].RowTop, 3);
    }

    [Fact]
    public void L2_a_page_with_fewer_lines_keeps_its_rows_in_place()
    {
        var lines = SongE1();
        var style = new KaraokeStyle { LinesToDisplay = 2 };

        var full = Layout(lines, style, pageIndex: 0);
        var single = Layout(lines, style, pageIndex: 1);   // solo la frase 2

        Assert.Single(single.Lines);
        Assert.Equal(full.Lines[0].RowTop, single.Lines[0].RowTop, 3);
    }

    [Fact]
    public void L2_lines_to_display_and_values_are_clamped()
    {
        var style = new KaraokeStyle { LinesToDisplay = 99, LineSpacing = 50, FontSize = 1 };
        var layout = Layout(SongE1(), style);

        Assert.Equal(16f, layout.FontSize, 3);                       // mínimo 16
        Assert.Equal(16f * 3.0f, layout.Lines[0].RowHeight, 3);      // interlineado máximo 3
        Assert.Equal((1080 - 4 * 48f) / 2f, layout.Lines[0].RowTop, 3);   // 4 filas
    }

    [Theory]
    [InlineData(LyricsAlignment.Left, 115.2f)]
    [InlineData(LyricsAlignment.Center, 704f)]                 // (1920 - 512) / 2
    [InlineData(LyricsAlignment.Right, 1920 - 115.2f - 512f)]
    public void L3_L5_first_word_follows_the_alignment_and_the_margin(LyricsAlignment alignment, float expectedX)
    {
        var layout = Layout(SongE1(), new KaraokeStyle { Alignment = alignment });

        Assert.Equal(expectedX, layout.Lines[0].Words[0].X, 2);
    }

    [Fact]
    public void L5_each_word_starts_after_the_previous_one_plus_a_space()
    {
        var words = Layout(SongE1(), new KaraokeStyle()).Lines[0].Words;

        Assert.Equal("Hola", words[0].Text);
        Assert.Equal(new WordRef(0, 0), words[0].Word);
        Assert.Equal(4 * 32f, words[0].Width, 3);
        Assert.Equal(704f + 4 * 32f + 32f, words[1].X, 3);
        Assert.Equal(new WordRef(0, 1), words[1].Word);
        Assert.Equal(words[1].X + 5 * 32f + 32f, words[2].X, 3);
    }

    [Fact]
    public void L4_a_page_that_does_not_fit_shrinks_as_a_whole_and_rows_stay()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word(new string('x', 100), 1000, 2000)),   // 100 × 32 = 3200 > 1689,6
            Line(false, Word("corta", 2000, 3000)),
        };
        var normal = Layout(SongE1(), new KaraokeStyle());

        var layout = Layout(lines, new KaraokeStyle());

        var expected = 64f * 1689.6f / 3200f;
        Assert.Equal(expected, layout.FontSize, 2);
        Assert.Equal(expected / 2f * 5, layout.Lines[1].Words[0].Width, 2);   // la otra frase también se encoge
        Assert.Equal(1689.6f, layout.Lines[0].Words[0].Width, 1);             // la ancha llena el ancho útil
        Assert.Equal(normal.Lines[0].RowTop, layout.Lines[0].RowTop, 3);
        Assert.Equal(normal.Lines[1].RowTop, layout.Lines[1].RowTop, 3);
    }

    [Fact]
    public void L4_shrinking_never_goes_below_40_percent()
    {
        var lines = new List<LyricLine> { Line(true, Word(new string('x', 1000), 1000, 2000)) };

        var layout = Layout(lines, new KaraokeStyle());

        Assert.Equal(64f * 0.4f, layout.FontSize, 3);
    }
}
