using FurSing.Core.Model;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Reglas P1-P8 con la letra de referencia (ver <see cref="RenderingTestKit.SongE1"/>).</summary>
public class LyricPagerTests
{
    [Fact]
    public void Two_lines_per_page_gives_the_worked_example()
    {
        var pages = LyricPager.BuildPages(SongE1(), 2);

        Assert.Equal(2, pages.Count);
        AssertPage(pages[0], first: 0, count: 2, start: 10000, end: 14000, show: 8000, hide: 14600);
        AssertPage(pages[1], first: 2, count: 1, start: 20000, end: 22100, show: 18000, hide: 22700);
        Assert.Equal([0, 1], pages[0].Lines);
        Assert.Equal([2], pages[1].Lines);
        Assert.Null(LyricPager.FindVisible(pages, 16000));
    }

    [Fact]
    public void Out_of_order_times_never_give_ShowMs_after_HideMs_and_use_min_start_max_end()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("a", 10000, 20000)),
            Line(true, Word("b", 14000, 15000), Word("c", 12000, 13000)),
        };

        var pages = LyricPager.BuildPages(lines, 1);

        Assert.Equal(12000, pages[1].StartMs);
        Assert.Equal(15000, pages[1].EndMs);
        Assert.All(pages, p => Assert.True(p.ShowMs <= p.HideMs));
    }

    [Fact]
    public void One_line_per_page_hands_over_without_a_gap()
    {
        var pages = LyricPager.BuildPages(SongE1(), 1);

        Assert.Equal(3, pages.Count);
        AssertPage(pages[0], 0, 1, 10000, 12000, 8000, 12000);
        AssertPage(pages[1], 1, 1, 12000, 14000, 12000, 14600);
        AssertPage(pages[2], 2, 1, 20000, 22100, 18000, 22700);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(99, 4)]
    public void P1_lines_per_page_is_clamped(int requested, int effective)
    {
        var lines = new List<LyricLine>();
        for (var i = 0; i < 8; i++)
            lines.Add(Line(i == 0, Word("a", 1000 * i + 5000, 1000 * i + 5500)));

        var pages = LyricPager.BuildPages(lines, requested);

        Assert.Equal(8 / effective, pages.Count);
        Assert.All(pages, p => Assert.Equal(effective, p.LineCount));
    }

    [Fact]
    public void P2_empty_lines_are_skipped_and_do_not_count_toward_the_page()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("a", 5000, 5500)),
            Line(false),
            Line(false, Word("b", 6000, 6500)),
            Line(false, Word("c", 7000, 7500)),
        };

        var pages = LyricPager.BuildPages(lines, 2);

        Assert.Equal(2, pages.Count);
        Assert.Equal([0, 2], pages[0].Lines);
        Assert.Equal([3], pages[1].Lines);
        Assert.Equal(0, pages[0].FirstLine);
        Assert.Equal(2, pages[0].LineCount);
    }

    [Fact]
    public void P3_a_stanza_start_always_opens_a_new_page()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("a", 5000, 5500)),
            Line(true, Word("b", 6000, 6500)),
            Line(false, Word("c", 7000, 7500)),
        };

        var pages = LyricPager.BuildPages(lines, 4);

        Assert.Equal(2, pages.Count);
        Assert.Equal([0], pages[0].Lines);
        Assert.Equal([1, 2], pages[1].Lines);
    }

    [Fact]
    public void P4_a_page_without_synced_words_is_not_returned()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("a", 5000, 5500)),
            Line(true, Word("b")),
            Line(true, Word("c", 9000, 9500)),
        };

        var pages = LyricPager.BuildPages(lines, 2);

        Assert.Equal(2, pages.Count);
        Assert.Equal(0, pages[0].FirstLine);
        Assert.Equal(2, pages[1].FirstLine);
        Assert.Equal(7000, pages[1].ShowMs);   // el hueco sin tiempos no produce página
    }

    [Fact]
    public void P5_times_come_from_the_first_and_last_synced_words_of_the_page()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("x"), Word("a", 5000, 5500), Word("b")),
            Line(false, Word("c", 6000, 6400), Word("y")),
        };

        var page = Assert.Single(LyricPager.BuildPages(lines, 2));

        Assert.Equal(5000, page.StartMs);
        Assert.Equal(6400, page.EndMs);
    }

    [Fact]
    public void P6_show_is_never_negative_and_never_before_the_previous_page_ends()
    {
        var lines = new List<LyricLine>
        {
            Line(true, Word("a", 500, 1500)),
            Line(true, Word("b", 2000, 3000)),
        };

        var pages = LyricPager.BuildPages(lines, 1);

        Assert.Equal(0, pages[0].ShowMs);               // 500 - 2000 < 0
        Assert.Equal(1500, pages[1].ShowMs);            // max(0, 0, fin de la anterior)
        Assert.Equal(1500, pages[0].HideMs);            // min(1500 + 600, 1500)
        Assert.Equal(3600, pages[1].HideMs);            // la última: fin + permanencia
    }

    [Fact]
    public void P7_find_visible_includes_show_and_excludes_hide_and_intervals_never_overlap()
    {
        var pages = LyricPager.BuildPages(SongE1(), 1);

        Assert.Null(LyricPager.FindVisible(pages, 7999));
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 8000));
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 11999));
        Assert.Same(pages[1], LyricPager.FindVisible(pages, 12000));
        Assert.Same(pages[1], LyricPager.FindVisible(pages, 14599));
        Assert.Null(LyricPager.FindVisible(pages, 14600));

        for (var t = 0; t < 25000; t += 50)
        {
            var visible = pages.Count(p => t >= p.ShowMs && t < p.HideMs);
            Assert.True(visible <= 1);
        }
    }

    [Fact]
    public void P8_progress_is_zero_before_one_after_and_linear_between()
    {
        var word = Word("a", 1000, 3000);

        Assert.Equal(0, LyricPager.GetProgress(word, 0));
        Assert.Equal(0, LyricPager.GetProgress(word, 1000));
        Assert.Equal(0.25, LyricPager.GetProgress(word, 1500), 6);
        Assert.Equal(0.5, LyricPager.GetProgress(word, 2000), 6);
        Assert.Equal(1, LyricPager.GetProgress(word, 3000));
        Assert.Equal(1, LyricPager.GetProgress(word, 9000));
        Assert.Equal(0, LyricPager.GetProgress(Word("b"), 5000));
    }

    private static void AssertPage(LyricPage page, int first, int count, int start, int end, int show, int hide)
    {
        Assert.Equal(first, page.FirstLine);
        Assert.Equal(count, page.LineCount);
        Assert.Equal(start, page.StartMs);
        Assert.Equal(end, page.EndMs);
        Assert.Equal(show, page.ShowMs);
        Assert.Equal(hide, page.HideMs);
    }
}
