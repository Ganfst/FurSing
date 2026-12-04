using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>R-NORM: reparación estructural hasta la forma normal.</summary>
public sealed class NormalizeTests
{
    private static List<LyricLine> Five() => LyricsParser.Parse("A B C D E");

    private static void Set(List<LyricLine> lines, int word, int? start, int? end)
    {
        lines[0].Words[word].StartMs = start;
        lines[0].Words[word].EndMs = end;
    }

    [Fact]
    public void Step1_unsynced_word_loses_its_end()
    {
        var lines = Five();
        Set(lines, 0, null, 500);

        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertUnsynced(lines, 0, 0);
    }

    [Fact]
    public void Step2_negative_start_is_unsynced()
    {
        var lines = Five();
        Set(lines, 0, -5, 100);

        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertUnsynced(lines, 0, 0);
    }

    [Fact]
    public void Step2_start_too_close_to_the_last_kept_word_is_unsynced_and_last_does_not_change()
    {
        var lines = Five();
        Set(lines, 0, 1000, 1020);
        Set(lines, 1, 1049, 1200);   // < 1000 + 50: se descarta
        Set(lines, 2, 1050, 1300);   // se compara con la última conservada (1000): se mantiene

        LyricsTiming.Normalize(lines);

        AssertUnsynced(lines, 0, 1);
        Assert.Equal(1050, lines[0].Words[2].StartMs);
        Assert.Equal(1050, lines[0].Words[0].EndMs);   // su fin corto se deriva: la siguiente sincronizada empieza en 1050
    }

    [Fact]
    public void Step3_overlapping_end_is_trimmed_to_the_next_start()
    {
        var lines = Five();
        Set(lines, 0, 1000, 5000);
        Set(lines, 1, 2000, 2500);

        Assert.True(LyricsTiming.Normalize(lines) >= 1);

        AssertWord(lines, 0, 0, 1000, 2000);
        AssertWord(lines, 0, 1, 2000, 2500);
    }

    [Fact]
    public void Step3_applies_across_lines_and_zero_word_lines()
    {
        var lines = Song();
        lines.Insert(1, new LyricLine());
        lines[0].Words[2].StartMs = 1000;
        lines[0].Words[2].EndMs = 9000;
        lines[2].Words[0].StartMs = 3000;
        lines[2].Words[0].EndMs = 3500;

        LyricsTiming.Normalize(lines);

        AssertWord(lines, 0, 2, 1000, 3000);
    }

    [Fact]
    public void Step4_missing_or_short_ends_are_derived_with_the_cap_and_no_duration()
    {
        var lines = Five();
        Set(lines, 0, 1000, null);
        Set(lines, 1, 2000, 2020);   // fin menor que inicio + 50
        Set(lines, 3, 9000, null);

        var changed = LyricsTiming.Normalize(lines, 2500);

        Assert.Equal(3, changed);
        AssertWord(lines, 0, 0, 1000, 2000);   // la siguiente es la misma frase y está sincronizada
        AssertWord(lines, 0, 1, 2000, 4500);   // la siguiente de su frase (C) no está sincronizada: inicio + tope
        AssertWord(lines, 0, 3, 9000, 11500);
    }

    [Fact]
    public void Step4_derived_end_of_a_phrase_final_word_uses_the_cap_and_the_next_synced_start()
    {
        var lines = Song();
        lines[0].Words[2].StartMs = 1000;
        lines[0].Words[2].EndMs = null;
        lines[1].Words[1].StartMs = 20000;
        lines[1].Words[1].EndMs = null;

        LyricsTiming.Normalize(lines, 400);

        AssertWord(lines, 0, 2, 1000, 1400);
        AssertWord(lines, 1, 1, 20000, 20400);
    }

    [Fact]
    public void Cap_is_clamped_to_its_valid_range()
    {
        var low = Song();
        low[0].Words[2].StartMs = 1000;
        LyricsTiming.Normalize(low, 10);
        Assert.Equal(1300, low[0].Words[2].EndMs);

        var high = Song();
        high[0].Words[2].StartMs = 1000;
        LyricsTiming.Normalize(high, 99999);
        Assert.Equal(11000, high[0].Words[2].EndMs);

        var normal = Song();
        normal[0].Words[2].StartMs = 1000;
        LyricsTiming.Normalize(normal);
        Assert.Equal(2500, normal[0].Words[2].EndMs);
    }

    [Fact]
    public void Returns_the_number_of_distinct_words_changed_and_is_idempotent()
    {
        var lines = Five();
        Set(lines, 0, 1000, 1200);
        Set(lines, 1, 1020, 1100);   // descartada
        Set(lines, 2, 1060, null);   // fin derivado; recorta a A
        Set(lines, 3, -5, 100);      // descartada
        Set(lines, 4, null, 99);     // fin eliminado

        var changed = LyricsTiming.Normalize(lines);

        Assert.Equal(5, changed);
        AssertWord(lines, 0, 0, 1000, 1060);
        AssertWord(lines, 0, 2, 1060, 2560);
        AssertNormalForm(lines);
        Assert.Equal(0, LyricsTiming.Normalize(lines));
    }

    [Fact]
    public void Lyrics_already_in_normal_form_are_not_changed()
    {
        var lines = SongE1Final();
        var before = Snapshot(lines);

        Assert.Equal(0, LyricsTiming.Normalize(lines));
        Assert.Equal(before, Snapshot(lines));
    }

    [Fact]
    public void Normalize_makes_arbitrary_garbage_normal()
    {
        var random = new Random(12345);
        for (var round = 0; round < 200; round++)
        {
            var lines = Song();
            foreach (var word in lines.SelectMany(l => l.Words))
            {
                if (random.Next(4) == 0)
                    continue;
                word.StartMs = random.Next(-100, 3000);
                word.EndMs = random.Next(3) == 0 ? null : random.Next(-100, 5000);
            }

            LyricsTiming.Normalize(lines, random.Next(0, 12000));
            AssertNormalForm(lines, $"ronda {round}");
            Assert.Equal(0, LyricsTiming.Normalize(lines));
        }
    }

    [Fact]
    public void Normalize_throws_for_null()
    {
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Normalize(null!));
    }
}
