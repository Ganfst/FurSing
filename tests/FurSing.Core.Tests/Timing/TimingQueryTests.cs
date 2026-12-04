using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>Constantes, opciones, conversiones, compensación y consultas sobre la letra.</summary>
public sealed class TimingQueryTests
{
    [Fact]
    public void Rules_have_the_contract_values()
    {
        Assert.Equal(50, TimingRules.MinWordMs);
        Assert.Equal(1500, TimingRules.DefaultPhraseEndCapMs);
        Assert.Equal(300, TimingRules.MinPhraseEndCapMs);
        Assert.Equal(10000, TimingRules.MaxPhraseEndCapMs);
        Assert.Equal(1000, TimingRules.MaxLatencyMs);
        Assert.Equal(20, TimingRules.MinQueueDelayMs);
        Assert.Equal(500, TimingRules.MaxQueueDelayMs);
        Assert.Equal(2000, TimingRules.PreRollMs);
        Assert.Equal(500, TimingRules.MinLeadInMs);
        Assert.Equal(150, TimingRules.ResumeGuardMs);
    }

    [Fact]
    public void Options_clamp_their_values()
    {
        Assert.Equal(0, new TimingOptions(-5).DurationMs);
        Assert.Equal(1500, new TimingOptions(1000).PhraseEndCapMs);
        Assert.Equal(300, new TimingOptions(1000, 10).PhraseEndCapMs);
        Assert.Equal(10000, new TimingOptions(1000, 99999).PhraseEndCapMs);
        Assert.Equal(new TimingOptions(5, 400), new TimingOptions(5, 400));
    }

    [Fact]
    public void WordRef_compares_in_document_order()
    {
        Assert.True(new WordRef(0, 5).CompareTo(new WordRef(1, 0)) < 0);
        Assert.True(new WordRef(1, 2).CompareTo(new WordRef(1, 1)) > 0);
        Assert.Equal(0, new WordRef(2, 2).CompareTo(new WordRef(2, 2)));
        Assert.Equal("(1,2)", new WordRef(1, 2).ToString());
    }

    [Fact]
    public void TimingStats_derives_unsynced_and_completeness()
    {
        Assert.Equal(3, new TimingStats(7, 4).UnsyncedWords);
        Assert.False(new TimingStats(7, 4).IsComplete);
        Assert.True(new TimingStats(7, 7).IsComplete);
        Assert.False(new TimingStats(0, 0).IsComplete);
    }

    [Theory]
    [InlineData(0.4, 0)]
    [InlineData(1.5, 2)]
    [InlineData(2.5, 3)]
    [InlineData(1234.4, 1234)]
    [InlineData(-0.5, 0)]
    [InlineData(-1000, 0)]
    public void ToMilliseconds_rounds_away_from_zero_and_never_goes_negative(double milliseconds, int expected)
    {
        Assert.Equal(expected, LyricsTiming.ToMilliseconds(TimeSpan.FromMilliseconds(milliseconds)));
    }

    [Fact]
    public void ToMilliseconds_clamps_to_int_max()
    {
        Assert.Equal(int.MaxValue, LyricsTiming.ToMilliseconds(TimeSpan.FromDays(100)));
        Assert.Equal(int.MaxValue, LyricsTiming.ToMilliseconds(TimeSpan.MaxValue));
        Assert.Equal(0, LyricsTiming.ToMilliseconds(TimeSpan.MinValue));
    }

    [Theory]
    [InlineData(1000, 0, 0, 1000)]
    [InlineData(1000, 100, 50, 850)]
    [InlineData(1000, 20, 0, 980)]
    [InlineData(1000, 500, 0, 500)]
    [InlineData(1000, 19, 0, 1000)]       // cola fuera de rango: se ignora
    [InlineData(1000, 501, 0, 1000)]
    [InlineData(1000, -100, 0, 1000)]
    [InlineData(1000, 0, 1000, 0)]
    [InlineData(1000, 0, 5000, 0)]        // latencia limitada a 1000
    [InlineData(5000, 0, 5000, 4000)]
    [InlineData(1000, 0, -300, 1000)]     // latencia negativa: 0
    [InlineData(100, 500, 1000, 0)]       // nunca negativo
    [InlineData(0, 0, 0, 0)]
    public void CompensateMarkTime_follows_the_rule(int position, int queue, int latency, int expected)
    {
        Assert.Equal(expected, LyricsTiming.CompensateMarkTime(position, queue, latency));
    }

    [Fact]
    public void CompensateMarkTime_does_not_overflow()
    {
        Assert.Equal(0, LyricsTiming.CompensateMarkTime(int.MinValue, 500, 1000));
        Assert.Equal(int.MaxValue - 1000, LyricsTiming.CompensateMarkTime(int.MaxValue, 0, 1000));
        Assert.Equal(int.MaxValue, LyricsTiming.CompensateMarkTime(int.MaxValue, 0, 0));
    }

    [Fact]
    public void Count_reports_total_and_synced_words()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(1, 1), Options());

        Assert.Equal(new TimingStats(7, 6), LyricsTiming.Count(lines));
        Assert.Equal(new TimingStats(0, 0), LyricsTiming.Count([]));
        Assert.Equal(new TimingStats(7, 0), LyricsTiming.Count(Song()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Count(null!));
    }

    [Fact]
    public void FindNextToMark_is_the_first_unsynced_word()
    {
        var lines = Song();
        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindNextToMark(lines));

        MarkAll(lines, Options(), 1000, 2000, 3000, 4000);
        Assert.Equal(new WordRef(1, 1), LyricsTiming.FindNextToMark(lines));

        Assert.Null(LyricsTiming.FindNextToMark(SongE1Final()));
        Assert.Null(LyricsTiming.FindNextToMark([]));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.FindNextToMark(null!));
    }

    [Fact]
    public void FindNextToMark_skips_lines_without_words()
    {
        var lines = Song();
        lines.Insert(0, new LyricLine());

        Assert.Equal(new WordRef(1, 0), LyricsTiming.FindNextToMark(lines));
    }

    [Fact]
    public void GetSyncedNeighbours_finds_the_nearest_synced_words_around_any_word()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());   // mundo
        LyricsTiming.ClearWord(lines, new WordRef(1, 0), Options());   // Adiós

        Assert.Equal((new WordRef(0, 0), new WordRef(0, 2)), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(0, 1)));
        Assert.Equal((new WordRef(0, 2), new WordRef(1, 1)), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(1, 0)));
        // Una palabra sincronizada: sus vecinos no la incluyen.
        Assert.Equal((new WordRef(0, 2), new WordRef(2, 0)), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(1, 1)));
        Assert.Equal((null, new WordRef(0, 2)), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(0, 0)));
        Assert.Equal((new WordRef(2, 0), null), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(2, 1)));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.GetSyncedNeighbours(null!, new WordRef(0, 0)));
    }

    [Fact]
    public void GetSyncedNeighbours_crosses_lines_without_words()
    {
        var lines = SongE1Final();
        lines.Insert(1, new LyricLine());

        Assert.Equal((new WordRef(0, 2), new WordRef(2, 1)), LyricsTiming.GetSyncedNeighbours(lines, new WordRef(2, 0)));
    }

    [Fact]
    public void FindWordAt_includes_the_start_and_excludes_the_end()
    {
        var lines = SongE1Final();

        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindWordAt(lines, 10000));
        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindWordAt(lines, 10399));
        Assert.Equal(new WordRef(0, 1), LyricsTiming.FindWordAt(lines, 10400));
        Assert.Equal(new WordRef(1, 1), LyricsTiming.FindWordAt(lines, 13999));
        Assert.Null(LyricsTiming.FindWordAt(lines, 14000));
        Assert.Null(LyricsTiming.FindWordAt(lines, 9999));
        Assert.Null(LyricsTiming.FindWordAt(lines, 30000));
        Assert.Null(LyricsTiming.FindWordAt(Song(), 0));
    }

    [Fact]
    public void FindWordAt_returns_the_first_in_document_order_when_words_overlap()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 3000;
        lines[0].Words[1].StartMs = 2000;
        lines[0].Words[1].EndMs = 4000;

        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindWordAt(lines, 2500));
    }

    [Fact]
    public void FindFirstEndingAfter_returns_the_first_synced_word_whose_end_is_later()
    {
        var lines = SongE1Final();

        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindFirstEndingAfter(lines, 0));
        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindFirstEndingAfter(lines, 10399));
        Assert.Equal(new WordRef(0, 1), LyricsTiming.FindFirstEndingAfter(lines, 10400));   // el fin es exclusivo
        Assert.Equal(new WordRef(1, 1), LyricsTiming.FindFirstEndingAfter(lines, 12999));
        Assert.Equal(new WordRef(2, 0), LyricsTiming.FindFirstEndingAfter(lines, 14000));
        Assert.Null(LyricsTiming.FindFirstEndingAfter(lines, 22100));
        Assert.Null(LyricsTiming.FindFirstEndingAfter(Song(), 0));
    }

    [Fact]
    public void FindFirstEndingAfter_ignores_unsynced_words()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 0), Options());

        Assert.Equal(new WordRef(0, 1), LyricsTiming.FindFirstEndingAfter(lines, 0));
    }

    [Fact]
    public void HasPassedMarkWindow_needs_a_next_word_and_a_later_synced_word()
    {
        var lines = Song();
        Assert.False(LyricsTiming.HasPassedMarkWindow(lines, 999999));   // nada sincronizado

        lines[0].Words[2].StartMs = 12000;
        lines[0].Words[2].EndMs = 13500;
        Assert.False(LyricsTiming.HasPassedMarkWindow(lines, 11950));
        Assert.True(LyricsTiming.HasPassedMarkWindow(lines, 11951));

        Assert.False(LyricsTiming.HasPassedMarkWindow(SongE1Final(), 999999));   // sin siguiente
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.HasPassedMarkWindow(null!, 0));
    }

    [Fact]
    public void HasPassedMarkWindow_is_false_when_the_only_synced_words_precede_the_cursor()
    {
        var lines = Song();
        MarkAll(lines, Options(), 1000, 2000);

        Assert.False(LyricsTiming.HasPassedMarkWindow(lines, 999999));
    }
}
