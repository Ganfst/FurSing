using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>R-END (DeriveEnd) y R-CLEAR (ClearAll, ClearFrom, ClearWord).</summary>
public sealed class DeriveEndAndClearTests
{
    [Fact]
    public void DeriveEnd_is_null_for_an_unsynced_word()
    {
        Assert.Null(LyricsTiming.DeriveEnd(Song(), new WordRef(0, 0), Options()));
    }

    [Fact]
    public void DeriveEnd_uses_the_start_of_the_next_synced_word_of_the_same_line()
    {
        var lines = SongE1Final();

        Assert.Equal(10400, LyricsTiming.DeriveEnd(lines, new WordRef(0, 0), Options()));
        Assert.Equal(12500, LyricsTiming.DeriveEnd(lines, new WordRef(1, 0), Options()));
    }

    [Fact]
    public void DeriveEnd_of_a_phrase_final_word_is_start_plus_cap_limited_by_the_next_synced_word()
    {
        var lines = SongE1Final();

        Assert.Equal(11900, LyricsTiming.DeriveEnd(lines, new WordRef(0, 2), Options(capMs: 1000)));   // 10900 + 1000
        Assert.Equal(12000, LyricsTiming.DeriveEnd(lines, new WordRef(0, 2), Options(capMs: 1500)));   // 12400 limitada por Adiós
        Assert.Equal(12000, LyricsTiming.DeriveEnd(lines, new WordRef(0, 2), Options(capMs: 5000)));   // limitada por Adiós
        Assert.Equal(11200, LyricsTiming.DeriveEnd(lines, new WordRef(0, 2), Options(capMs: 300)));
    }

    [Fact]
    public void DeriveEnd_uses_the_next_synced_word_even_across_an_unsynced_gap_in_the_same_line()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());   // hueco entre Hola y cruel

        Assert.Equal(10900, LyricsTiming.DeriveEnd(lines, new WordRef(0, 0), Options()));   // min(10000 + 1500, 10900)
    }

    [Fact]
    public void DeriveEnd_is_clipped_to_the_duration_only_when_the_duration_fits_the_word()
    {
        var lines = Song();
        lines[1].Words[1].StartMs = 20000;
        lines[1].Words[1].EndMs = 20100;

        Assert.Equal(20600, LyricsTiming.DeriveEnd(lines, new WordRef(1, 1), Options(durationMs: 20600)));
        Assert.Equal(20050, LyricsTiming.DeriveEnd(lines, new WordRef(1, 1), Options(durationMs: 20050)));
        Assert.Equal(21500, LyricsTiming.DeriveEnd(lines, new WordRef(1, 1), Options(durationMs: 20049)));   // no cabe: se ignora
        Assert.Equal(21500, LyricsTiming.DeriveEnd(lines, new WordRef(1, 1), Options(durationMs: 0)));
    }

    [Fact]
    public void DeriveEnd_does_not_modify_anything()
    {
        var lines = SongE1Final();
        var before = Snapshot(lines);

        LyricsTiming.DeriveEnd(lines, new WordRef(0, 2), Options());

        Assert.Equal(before, Snapshot(lines));
    }

    [Fact]
    public void Methods_taking_a_word_throw_when_it_does_not_exist()
    {
        var lines = Song();
        var options = Options();

        foreach (var bad in new[] { new WordRef(-1, 0), new WordRef(0, -1), new WordRef(3, 0), new WordRef(0, 3), new WordRef(1, 2) })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.DeriveEnd(lines, bad, options));
            Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.ClearFrom(lines, bad, options));
            Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.ClearWord(lines, bad, options));
            Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.GetSyncedNeighbours(lines, bad));
        }
    }

    [Fact]
    public void Clear_methods_throw_for_null_arguments()
    {
        var lines = Song();

        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearAll(null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearFrom(null!, new WordRef(0, 0), Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearFrom(lines, new WordRef(0, 0), null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearWord(null!, new WordRef(0, 0), Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearWord(lines, new WordRef(0, 0), null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.DeriveEnd(lines, new WordRef(0, 0), null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.DeriveEnd(null!, new WordRef(0, 0), Options()));
    }

    [Fact]
    public void ClearAll_clears_every_word_and_counts_the_synced_ones()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 0), Options());

        var count = LyricsTiming.ClearAll(lines);

        Assert.Equal(6, count);
        Assert.All(lines.SelectMany(l => l.Words), w => Assert.Equal((null, null), (w.StartMs, w.EndMs)));
        Assert.Equal(0, LyricsTiming.ClearAll(lines));
    }

    [Fact]
    public void E8_ClearFrom_keeps_the_previous_end_when_it_was_already_right()
    {
        var lines = SongE1Final();

        var cleared = LyricsTiming.ClearFrom(lines, new WordRef(2, 0), Options());

        Assert.Equal(2, cleared);
        AssertWord(lines, 1, 1, 12500, 14000);
        AssertUnsynced(lines, 2, 0);
        AssertUnsynced(lines, 2, 1);
    }

    [Fact]
    public void E8_ClearFrom_restores_an_end_that_a_bad_early_mark_had_trimmed()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400, 10900, 12000, 12500, 13000);
        AssertWord(lines, 1, 1, 12500, 13000);

        var cleared = LyricsTiming.ClearFrom(lines, new WordRef(2, 0), Options());

        Assert.Equal(1, cleared);
        AssertWord(lines, 1, 1, 12500, 14000);
    }

    [Fact]
    public void ClearFrom_restores_the_end_of_the_previous_word_in_the_same_line()
    {
        var lines = SongE1Final();

        var cleared = LyricsTiming.ClearFrom(lines, new WordRef(0, 2), Options());

        Assert.Equal(5, cleared);
        AssertWord(lines, 0, 1, 10400, 11900);   // 10400 + 1500, ya no hay palabras posteriores
    }

    [Fact]
    public void ClearFrom_an_unsynced_hole_still_restores_the_last_synced_word_before_it()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());   // Hola 10000-10900, hueco, cruel 10900...

        var cleared = LyricsTiming.ClearFrom(lines, new WordRef(0, 1), Options());

        Assert.Equal(5, cleared);
        AssertWord(lines, 0, 0, 10000, 11500);
    }

    [Fact]
    public void ClearFrom_with_nothing_synced_to_clear_changes_nothing()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000);
        lines[0].Words[0].EndMs = 10500;   // un fin que ninguna regla debe tocar

        var cleared = LyricsTiming.ClearFrom(lines, new WordRef(0, 1), Options());

        Assert.Equal(0, cleared);
        AssertWord(lines, 0, 0, 10000, 10500);
    }

    [Fact]
    public void ClearFrom_the_first_word_has_no_previous_word_to_fix()
    {
        var lines = SongE1Final();

        Assert.Equal(7, LyricsTiming.ClearFrom(lines, new WordRef(0, 0), Options()));
        Assert.Equal(0, LyricsTiming.Count(lines).SyncedWords);
    }

    [Fact]
    public void ClearFrom_clips_the_restored_end_to_the_duration()
    {
        var options = Options(durationMs: 14200);
        var lines = Song();
        MarkAll(lines, options, 10000, 10400, 10900, 12000, 12500, 13000);

        LyricsTiming.ClearFrom(lines, new WordRef(2, 0), options);

        AssertWord(lines, 1, 1, 12500, 14000);
        LyricsTiming.ClearFrom(lines, new WordRef(1, 1), Options(durationMs: 13300));
        AssertWord(lines, 1, 0, 12000, 13300);
    }

    [Fact]
    public void E9_ClearWord_gives_the_previous_word_its_derived_end()
    {
        var lines = SongE1Final();

        var cleared = LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());

        Assert.True(cleared);
        AssertUnsynced(lines, 0, 1);
        AssertWord(lines, 0, 0, 10000, 10900);
        AssertWord(lines, 0, 2, 10900, 12000);
    }

    [Fact]
    public void ClearWord_of_an_unsynced_word_returns_false_and_changes_nothing()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000);
        var before = Snapshot(lines);

        Assert.False(LyricsTiming.ClearWord(lines, new WordRef(0, 2), Options()));
        Assert.Equal(before, Snapshot(lines));
    }

    [Fact]
    public void ClearWord_of_the_first_word_has_no_previous_word_to_fix()
    {
        var lines = SongE1Final();

        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(0, 0), Options()));
        AssertUnsynced(lines, 0, 0);
        AssertWord(lines, 0, 1, 10400, 10900);
    }

    [Fact]
    public void ClearWord_restores_the_previous_word_in_another_line()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400, 10900, 12000, 12500, 13000);   // luna recortada a 13000

        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(2, 0), Options()));

        AssertWord(lines, 1, 1, 12500, 14000);
    }

    [Fact]
    public void ClearWord_of_a_word_in_the_middle_leaves_a_hole_and_keeps_normal_form()
    {
        var lines = SongE1Final();

        LyricsTiming.ClearWord(lines, new WordRef(1, 0), Options());

        AssertNormalForm(lines);
        Assert.Equal(new WordRef(1, 0), LyricsTiming.FindNextToMark(lines));
        AssertWord(lines, 0, 2, 10900, 12400);   // min(10900 + 1500, Luna@12500) = 12400
    }
}
