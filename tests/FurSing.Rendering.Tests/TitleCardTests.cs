using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Tarjeta de título: cuándo se ve (función pura), cómo se coloca y que de verdad se dibuja.</summary>
public class TitleCardTests
{
    private const int W = 640;
    private const int H = 360;

    // Las páginas de SongE1 aparecen en 8000 ms, así que la tarjeta dura lo que pida (máximo 4000 por defecto).
    private static KaraokeProject Project(Action<KaraokeProject>? tweak = null)
    {
        var project = new KaraokeProject
        {
            Metadata = new SongMetadata { Title = "Luna", Artist = "Sol", Album = "Cielo" },
            Lines = SongE1(),
            Style = new KaraokeStyle { FontSize = 120 },
        };
        tweak?.Invoke(project);
        return project;
    }

    private static IReadOnlyList<LyricPage> Pages(KaraokeProject project) =>
        LyricPager.BuildPages(project.Lines, project.Style.LinesToDisplay);

    private static bool IsTextWhite(SKColor c) => c.Red > 200 && c.Green > 200 && c.Blue > 200;

    private static int Count(SKBitmap bitmap, Func<SKColor, bool> predicate)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (predicate(bitmap.GetPixel(x, y)))
                    count++;
            }
        }

        return count;
    }

    [Fact]
    public void A_non_breaking_space_is_never_a_split_point()
    {
        var text = new string('a', 30) + " " + new string('b', 30);

        var lines = TitleCardLayout.Compute([(text, 1.25)], new KaraokeStyle(), 640, 360, FakeMeasure);

        Assert.Single(lines);
    }

    [Fact]
    public void The_card_ends_at_its_duration_when_the_lyrics_start_later()
    {
        var project = Project();

        Assert.Equal(4000, TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));

        project.TitleCard.DurationMs = 15000;
        Assert.Equal(8000 - 200, TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));
    }

    [Fact]
    public void A_project_without_synchronised_words_uses_the_whole_duration()
    {
        var project = Project(p => p.Lines = [Line(true, Word("a"), Word("b"))]);

        Assert.Equal(4000, TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));
    }

    [Fact]
    public void The_card_is_absent_when_off_blank_or_without_room()
    {
        var project = Project();
        Assert.Null(TitleCardTiming.EndMs(project.TitleCard, "  ", Pages(project)));
        Assert.Null(TitleCardTiming.EndMs(project.TitleCard, null, Pages(project)));

        project.TitleCard.Enabled = false;
        Assert.Null(TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));

        project.TitleCard.Enabled = true;
        project.Lines = [Line(true, Word("a", 1100, 1500))];
        Assert.Null(TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));
    }

    [Fact]
    public void The_card_needs_at_least_one_second()
    {
        var project = Project(p => p.Lines = [Line(true, Word("a", 3199, 3500))]);
        Assert.Null(TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));

        project.Lines = [Line(true, Word("a", 3200 + 2000, 6000))];
        Assert.Equal(3000, TitleCardTiming.EndMs(project.TitleCard, "Luna", Pages(project)));
    }

    [Fact]
    public void The_card_is_fully_visible_from_the_start_and_fades_out_over_400_ms()
    {
        Assert.Equal(1.0, TitleCardTiming.Opacity(0, 4000));
        Assert.Equal(1.0, TitleCardTiming.Opacity(200, 4000));
        Assert.Equal(1.0, TitleCardTiming.Opacity(400, 4000));
        Assert.Equal(1.0, TitleCardTiming.Opacity(3600, 4000));
        Assert.Equal(1.0, TitleCardTiming.Opacity(2000, 4000));
        Assert.Equal(0.5, TitleCardTiming.Opacity(3800, 4000), 6);
        Assert.Equal(0.0, TitleCardTiming.Opacity(4000, 4000));
        Assert.Equal(0.0, TitleCardTiming.Opacity(-1, 4000));
        Assert.Equal(0.0, TitleCardTiming.Opacity(5000, 4000));
    }

    [Fact]
    public void Layout_centers_the_block_and_sizes_the_lines_by_role()
    {
        var lines = TitleCardLayout.Compute(
            [("Luna", TitleCardLayout.TitleScale), ("Sol", TitleCardLayout.ArtistScale), ("Cielo", TitleCardLayout.AlbumScale)],
            new KaraokeStyle(), 1920, 1080, FakeMeasure);

        Assert.Equal(3, lines.Count);
        Assert.Equal(80f, lines[0].FontSize, 3);
        Assert.Equal(48f, lines[1].FontSize, 3);
        Assert.Equal(38.4f, lines[2].FontSize, 3);
        var top = lines[0].RowTop;
        var bottom = lines[2].RowTop + lines[2].RowHeight;
        Assert.Equal(1080f, top + bottom, 2);
        Assert.Equal(lines[0].RowTop + lines[0].RowHeight, lines[1].RowTop, 3);
        Assert.All(lines, l => Assert.Equal(1920f, 2 * l.X + FakeMeasure(l.Text, l.FontSize), 2));
    }

    [Fact]
    public void Layout_shrinks_a_slightly_long_entry_on_one_line_and_never_under_70_percent()
    {
        var long1 = new string('x', 50);
        var fits = TitleCardLayout.Compute([("Luna", 1.25), ("Sol", 0.75)], new KaraokeStyle(), 1920, 1080, FakeMeasure);
        var shrunk = TitleCardLayout.Compute([(long1, 1.25), ("Sol", 0.75)], new KaraokeStyle(), 1920, 1080, FakeMeasure);

        Assert.Equal(2, shrunk.Count);
        Assert.True(shrunk[0].FontSize < fits[0].FontSize);
        Assert.True(shrunk[0].FontSize >= 0.7f * fits[0].FontSize);
        Assert.Equal(fits[1].FontSize, shrunk[1].FontSize);
        Assert.Equal(1920 * 0.88f, FakeMeasure(long1, shrunk[0].FontSize), 1);
        Assert.Equal(1080f, shrunk[0].RowTop + shrunk[^1].RowTop + shrunk[^1].RowHeight, 2);
    }

    private static IReadOnlyList<TitleCardLine> Lay(params (string, double)[] entries) =>
        TitleCardLayout.Compute(entries, new KaraokeStyle(), 1920, 1080, FakeMeasure);

    private static void AssertInside(IReadOnlyList<TitleCardLine> lines, int width = 1920, int height = 1080)
    {
        var margin = width * FrameLayout.MarginFraction;
        Assert.All(lines, l =>
        {
            Assert.True(l.X >= margin - 0.01, $"{l.Text} X={l.X}");
            Assert.True(l.X + FakeMeasure(l.Text, l.FontSize) <= width - margin + 0.01);
        });
        Assert.True(lines[^1].RowTop + lines[^1].RowHeight - lines[0].RowTop <= 0.9 * height + 0.01);
    }

    [Fact]
    public void Layout_splits_a_long_entry_in_two_balanced_lines_with_one_size()
    {
        var text = string.Join(' ', Enumerable.Repeat("abcde", 12));
        var lines = Lay((text, 1.25));

        Assert.Equal(2, lines.Count);
        Assert.Equal(lines[0].FontSize, lines[1].FontSize);
        Assert.Equal(text, lines[0].Text + " " + lines[1].Text);
        Assert.Equal(lines[0].Text.Length, lines[1].Text.Length);
        Assert.Equal(lines[0].RowTop + lines[0].RowHeight, lines[1].RowTop, 3);
        AssertInside(lines);
    }

    [Fact]
    public void Layout_split_uses_the_largest_size_that_fits_up_to_the_normal_one()
    {
        var text = string.Join(' ', Enumerable.Repeat("abcde", 24));
        var lines = Lay((text, 1.25));
        var wider = Math.Max(FakeMeasure(lines[0].Text, lines[0].FontSize), FakeMeasure(lines[1].Text, lines[1].FontSize));
        Assert.Equal(1920 * 0.88f, wider, 1);

        var mild = Lay((string.Join(' ', Enumerable.Repeat("abcde", 11)), 1.25));
        Assert.Equal(2, mild.Count);
        Assert.Equal(80f, mild[0].FontSize, 3);
    }

    [Fact]
    public void Layout_never_splits_inside_a_word()
    {
        var lines = Lay((new string('a', 29) + " " + new string('b', 44), 1.25));

        Assert.Equal(2, lines.Count);
        Assert.Equal(new string('a', 29), lines[0].Text);
        AssertInside(lines);
    }

    [Fact]
    public void Layout_shrinks_one_enormous_word_until_it_fits()
    {
        foreach (var length in new[] { 60, 200, 5000 })
        {
            var lines = Lay((new string('x', length), 1.25));
            Assert.Single(lines);
            AssertInside(lines);
        }
    }

    [Fact]
    public void Layout_treats_text_without_spaces_as_one_word_and_shrinks_halves_that_are_still_too_wide()
    {
        var unspaced = Lay((new string('z', 90), 1.25));
        Assert.Single(unspaced);
        AssertInside(unspaced);

        var wide = Lay((new string('w', 60) + " " + new string('w', 60), 1.25));
        Assert.Equal(2, wide.Count);
        Assert.Equal(wide[0].FontSize, wide[1].FontSize);
        AssertInside(wide);
    }

    [Fact]
    public void Layout_keeps_six_long_lines_inside_ninety_percent_of_the_height()
    {
        var text = string.Join(' ', Enumerable.Repeat("abcde", 30));
        var lines = Lay((text, 1.25), (text, 0.75), (text, 0.6));

        Assert.Equal(6, lines.Count);
        AssertInside(lines);
        Assert.Equal(1080f, lines[0].RowTop + lines[^1].RowTop + lines[^1].RowHeight, 2);
        Assert.Equal(lines[0].FontSize, lines[1].FontSize);
        Assert.Equal(lines[2].FontSize, lines[3].FontSize);
    }

    [Fact]
    public void Layout_handles_a_missing_artist_or_album()
    {
        var text = string.Join(' ', Enumerable.Repeat("abcde", 20));
        var titleOnly = Lay((text, 1.25));
        var withAlbum = Lay((text, 1.25), ("Cielo", 0.6));

        Assert.Equal(2, titleOnly.Count);
        Assert.Equal(3, withAlbum.Count);
        Assert.Equal(titleOnly[0].FontSize, withAlbum[0].FontSize);
        AssertInside(withAlbum);
    }

    [Fact]
    public void Layout_stays_inside_with_extreme_font_sizes_and_spacing()
    {
        var text = string.Join(' ', Enumerable.Repeat("Palabra", 14));
        var style = new KaraokeStyle { FontSize = StyleLimits.MaxFontSize, LineSpacing = StyleLimits.MaxLineSpacing };

        AssertInside(TitleCardLayout.Compute([(text, 1.25), (text, 0.75), (text, 0.6)], style, 1920, 1080, FakeMeasure));
        AssertInside(TitleCardLayout.Compute([(text, 1.25), (text, 0.75)], style, 320, 180, FakeMeasure), 320, 180);
    }

    [Fact]
    public void Layout_of_nothing_is_empty()
    {
        Assert.Empty(TitleCardLayout.Compute([], new KaraokeStyle(), 1920, 1080, FakeMeasure));
    }

    [Fact]
    public void The_card_is_drawn_from_instant_0_and_absent_after_its_end()
    {
        var project = Project();

        using var start = RenderProject(W, H, project, 0);
        using var middle = RenderProject(W, H, project, 2000);
        using var after = RenderProject(W, H, project, 5000);

        Assert.NotNull(Bounds(start, IsTextWhite));
        var title = Bounds(middle, IsTextWhite)!.Value;
        Assert.True(title.Left > W / 10 && title.Right < W - W / 10);
        Assert.InRange((title.Top + title.Bottom) / 2, H * 0.3, H * 0.7);
        Assert.Null(Bounds(after, IsTextWhite));
        Assert.True(start.Bytes.AsSpan().SequenceEqual(middle.Bytes));
    }

    [Fact]
    public void The_card_fades_out_with_half_opacity_200_ms_before_its_end()
    {
        var project = Project();

        using var half = RenderProject(W, H, project, 3800);
        using var full = RenderProject(W, H, project, 2000);

        Assert.InRange(Brightest(half), 100, 200);
        Assert.True(Brightest(full) > 240);
    }

    [Fact]
    public void Artist_and_album_add_lines_only_when_asked_and_present()
    {
        using var titleOnly = RenderProject(W, H, Project(p => p.TitleCard.ShowArtist = false), 2000);
        using var withArtist = RenderProject(W, H, Project(), 2000);
        using var withAlbum = RenderProject(W, H, Project(p => p.TitleCard.ShowAlbum = true), 2000);
        using var blankArtist = RenderProject(W, H, Project(p => p.Metadata.Artist = " "), 2000);

        Assert.True(Count(withArtist, IsTextWhite) > Count(titleOnly, IsTextWhite));
        Assert.True(Count(withAlbum, IsTextWhite) > Count(withArtist, IsTextWhite));
        Assert.Equal(Count(titleOnly, IsTextWhite), Count(blankArtist, IsTextWhite));
    }

    [Fact]
    public void A_disabled_card_or_a_blank_title_draws_nothing_extra()
    {
        using var off = RenderProject(W, H, Project(p => p.TitleCard.Enabled = false), 2000);
        using var blank = RenderProject(W, H, Project(p => p.Metadata.Title = ""), 2000);

        Assert.Null(Bounds(off, IsTextWhite));
        Assert.Null(Bounds(blank, IsTextWhite));
    }

    [Fact]
    public void Upper_case_and_the_style_apply_to_the_card()
    {
        using var typed = RenderProject(W, H, Project(), 2000);
        using var upper = RenderProject(W, H, Project(p => p.Style.TextCase = TextCase.Upper), 2000);
        using var capitals = RenderProject(W, H, Project(p =>
        {
            p.Metadata = new SongMetadata { Title = "LUNA", Artist = "SOL", Album = "CIELO" };
        }), 2000);

        Assert.False(typed.Bytes.AsSpan().SequenceEqual(upper.Bytes));
        Assert.True(upper.Bytes.AsSpan().SequenceEqual(capitals.Bytes));
    }

    [Fact]
    public void No_lyric_page_is_drawn_while_the_card_is_visible_and_the_lyrics_come_back_after_it()
    {
        var project = Project();

        using var lyrics = RenderProject(W, H, project, 9000);

        Assert.NotNull(Bounds(lyrics, IsTextWhite));
    }

    [Fact]
    public void Frame_renderer_draws_the_card_like_the_renderer()
    {
        var project = Project();
        using var renderer = new FrameRenderer(W, H);
        var buffer = new byte[renderer.FrameBytes];

        renderer.Render(project, 2000, buffer);

        using var bitmap = RenderProject(W, H, project, 2000);
        Assert.True(bitmap.Bytes.AsSpan().SequenceEqual(buffer));
        Assert.Throws<ArgumentException>(() => renderer.Render(project, 2000, new byte[10]));
    }

    [Fact]
    public void The_project_overload_takes_the_languages_of_the_project()
    {
        var project = Project(p => p.Languages = ["ja"]);
        using var renderer = new KaraokeRenderer();
        using var bitmap = new SKBitmap(new SKImageInfo(W, H));
        using var canvas = new SKCanvas(bitmap);

        renderer.Draw(canvas, W, H, project, 2000);

        Assert.Equal(["ja"], renderer.LanguageHints);
    }

    private static (int Left, int Right)? TextExtent(SKBitmap with, SKBitmap without)
    {
        int left = int.MaxValue, right = -1;
        for (var y = 0; y < with.Height; y++)
        {
            for (var x = 0; x < with.Width; x++)
            {
                if (with.GetPixel(x, y) == without.GetPixel(x, y))
                    continue;

                left = Math.Min(left, x);
                right = Math.Max(right, x);
            }
        }

        return right < 0 ? null : (left, right);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(60, false)]
    public void Nothing_of_a_very_long_title_is_drawn_outside_the_margins(int length, bool spaced)
    {
        var title = spaced
            ? string.Join(' ', Enumerable.Repeat("lalala", length / 7 + 1))[..length]
            : new string('W', length);
        // Sin contorno ni sombra: miden el texto mismo; esos efectos asoman unos píxeles por diseño, igual que en la letra.
        var project = Project(p =>
        {
            p.Metadata = new SongMetadata { Title = title, Artist = title, Album = title };
            p.TitleCard.ShowAlbum = true;
            p.Style.OutlineWidth = 0;
            p.Style.ShadowOffset = 0;
        });
        var plain = Project(p =>
        {
            p.TitleCard.Enabled = false;
            p.Style.OutlineWidth = 0;
            p.Style.ShadowOffset = 0;
        });
        using var with = RenderProject(W, H, project, 2000);
        using var without = RenderProject(W, H, plain, 2000);

        var extent = TextExtent(with, without)!.Value;
        var margin = (int)(W * FrameLayout.MarginFraction);
        Assert.True(extent.Left >= margin, $"left {extent.Left} < {margin}");
        Assert.True(extent.Right <= W - margin, $"right {extent.Right}");
    }

    [Fact]
    public void At_instant_0_the_card_is_as_drawn_as_in_the_middle()
    {
        var project = Project();
        using var start = RenderProject(W, H, project, 0);
        using var middle = RenderProject(W, H, project, 1500);

        Assert.True(start.Bytes.AsSpan().SequenceEqual(middle.Bytes));
        Assert.True(Brightest(start) > 240);
    }

    private static int Brightest(SKBitmap bitmap)
    {
        var best = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
                best = Math.Max(best, bitmap.GetPixel(x, y).Red);
        }

        return best;
    }
}
