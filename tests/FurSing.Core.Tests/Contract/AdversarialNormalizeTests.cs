using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Casos adversos de <c>LyricsTiming.Normalize</c> sobre datos mal formados.</summary>
public class AdversarialNormalizeTests
{
    [Fact]
    public void Normal_sheet_returns_zero_and_is_untouched()
    {
        var lines = Song(E1Final);
        Assert.Equal(0, LyricsTiming.Normalize(lines));
        AssertTimes(lines, E1Final);
        Assert.Equal(0, LyricsTiming.Normalize(new List<LyricLine>()));
        Assert.Equal(0, LyricsTiming.Normalize(Song()));
    }

    [Fact]
    public void Unsynced_word_with_an_end_loses_it()
    {
        var lines = Sheet("A B", (1000, 1500), (null, 3000));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1500));
    }

    [Fact]
    public void Start_without_end_gets_the_derived_end_with_unknown_duration()
    {
        // Una sola palabra: 1000 + 1500.
        var lines = Sheet("A", (1000, null));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2500));

        // Dos palabras en la misma frase: A termina donde empieza B; B = 3000 + 1500.
        lines = Sheet("A B", (1000, null), (3000, null));
        Assert.Equal(2, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 3000), (3000, 4500));

        // Con una sin marcar entre medias y otra sincronizada después: min(1000 + 1500, 5000).
        lines = Sheet("A B C", (1000, null), U, (5000, 6000));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2500), U, (5000, 6000));
    }

    [Fact]
    public void Decreasing_start_is_unsynced_and_the_last_kept_word_does_not_change()
    {
        var lines = Sheet("A B C", (1000, 1500), (900, 1200), (2000, 2500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1500), U, (2000, 2500));
    }

    [Theory]
    [InlineData(1049, false)]
    [InlineData(1050, true)]
    public void Start_distance_of_50_is_the_boundary(int secondStart, bool kept)
    {
        var lines = Sheet("A B", (1000, 1100), (secondStart, secondStart + 150));
        var changed = LyricsTiming.Normalize(lines);
        if (kept)
        {
            // A termina en 1100 > 1050: se recorta a 1050.
            Assert.Equal(1, changed);
            AssertTimes(lines, (1000, 1050), (1050, 1200));
        }
        else
        {
            Assert.Equal(1, changed);
            AssertTimes(lines, (1000, 1100));
        }
    }

    [Fact]
    public void Negative_starts_are_unsynced_and_do_not_become_last()
    {
        var lines = Sheet("A B", (-5, 100), (1000, 1500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, U, (1000, 1500));

        lines = Sheet("A", (-5, null));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, U);

        // B negativa no cambia last: C (1020) sigue chocando con A (1000 + 50).
        lines = Sheet("A B C", (1000, 1500), (-5, 100), (1020, 1100));
        Assert.Equal(2, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1500));
    }

    [Fact]
    public void Overlapping_end_is_trimmed_to_the_next_start()
    {
        var lines = Sheet("A B", (1000, 5000), (2000, 2500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2000), (2000, 2500));

        lines = Sheet("A\nB", (1000, 5000), (2000, 2500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2000), (2000, 2500));
    }

    [Fact]
    public void Overlap_is_checked_against_the_next_synced_word_ignoring_unsynced_ones()
    {
        var lines = Sheet("A B C", (1000, 9000), U, (5000, 6000));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 5000), U, (5000, 6000));
    }

    [Fact]
    public void Ends_shorter_than_50_are_rederived_in_the_same_line_and_across_lines()
    {
        // Misma frase: la siguiente está sincronizada: el fin pasa a ser su inicio.
        var lines = Sheet("A B", (1000, 1010), (3000, 3500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 3000), (3000, 3500));

        // Otra frase: 1000 + 1500 = 2500 < 3000.
        lines = Sheet("A\nB", (1000, 1010), (3000, 3500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2500), (3000, 3500));

        // Fin menor que el inicio.
        lines = Sheet("A", (1000, 500));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2500));
    }

    [Fact]
    public void End_exactly_start_plus_50_is_kept_and_49_is_rederived()
    {
        var lines = Sheet("A\nB", (1000, 1050), (5000, 5100));
        Assert.Equal(0, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1050), (5000, 5100));

        lines = Sheet("A\nB", (1000, 1049), (5000, 5100));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 2500), (5000, 5100));
    }

    [Theory]
    [InlineData(100, 1300)]
    [InlineData(299, 1300)]
    [InlineData(300, 1300)]
    [InlineData(1500, 2500)]
    [InlineData(10000, 11000)]
    [InlineData(10001, 11000)]
    [InlineData(99999, 11000)]
    [InlineData(-5, 1300)]
    public void Cap_argument_is_clamped(int cap, int expectedEnd)
    {
        var lines = Sheet("A", (1000, null));
        LyricsTiming.Normalize(lines, cap);
        AssertTimes(lines, (1000, expectedEnd));
    }

    [Fact]
    public void Normalize_default_cap_is_1500()
    {
        var lines = Sheet("A", (1000, null));
        LyricsTiming.Normalize(lines);
        AssertTimes(lines, (1000, 2500));
    }

    [Fact]
    public void Several_defects_at_once_count_distinct_words_and_second_call_returns_zero()
    {
        // A kept; B unsynced with end -> cleared; C start 900 < 1050 -> unsynced; D kept with null end;
        // E start 2000 < 2050 -> unsynced. D derived: next word E is unsynced, so 2000 + 1500 = 3500.
        var lines = Sheet("A B C\nD E", (1000, 1500), (null, 2000), (900, 950), (2000, null), (2000, 3000));
        Assert.Equal(4, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1500), U, U, (2000, 3500), U);

        var snapshot = Snap(lines);
        Assert.Equal(0, LyricsTiming.Normalize(lines));
        Assert.Equal(snapshot, Snap(lines));
    }

    [Fact]
    public void Kept_pair_at_exact_distance_with_trimmed_end_counts_one_change()
    {
        var lines = Sheet("A B", (1000, 1500), (1050, 1100));
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        AssertTimes(lines, (1000, 1050), (1050, 1100));
    }

    [Fact]
    public void Zero_word_lines_are_ignored()
    {
        var lines = new List<LyricLine>
        {
            new(),
            new() { Words = [new LyricWord { Text = "A", StartMs = 1000, EndMs = null }] },
            new(),
            new() { Words = [new LyricWord { Text = "B", StartMs = 2000, EndMs = 2100 }] },
        };
        Assert.Equal(1, LyricsTiming.Normalize(lines));
        // A: otra frase, 1000 + 1500 = 2500, recortado a la siguiente sincronizada (B@2000).
        Assert.Equal(2000, lines[1].Words[0].EndMs);
    }

    [Fact]
    public void Normalize_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Normalize(null!));
    }
}
