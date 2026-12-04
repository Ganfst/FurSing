using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Casos adversos de consultas, DeriveEnd, borrado, PlanStart, ventana y compensación.</summary>
public class AdversarialQueryClearTests
{
    private static List<LyricLine> E1() => Song(E1Final);

    private static List<LyricLine> Hole() => Song((10000, 10900), U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));

    // ---------- DeriveEnd ----------

    [Theory]
    [InlineData(0, 1, 10900)]   // mundo: la siguiente de la frase (cruel) está sincronizada
    [InlineData(0, 2, 12000)]   // cruel: 10900 + 1500 = 12400, recortado por Adiós@12000
    [InlineData(1, 1, 14000)]   // luna: 12500 + 1500 = 14000 (Vuelve@20000 no recorta)
    [InlineData(2, 0, 20600)]   // Vuelve: la siguiente (ya) está sincronizada
    [InlineData(2, 1, 22100)]   // ya: 20600 + 1500
    public void DeriveEnd_on_a_complete_sheet(int line, int word, int expected)
    {
        var lines = E1();
        var before = Snap(lines);
        Assert.Equal(expected, LyricsTiming.DeriveEnd(lines, new WordRef(line, word), Opt()));
        Assert.Equal(before, Snap(lines));
    }

    [Fact]
    public void DeriveEnd_is_null_for_an_unsynced_word_and_modifies_nothing()
    {
        var lines = Hole();
        var before = Snap(lines);
        Assert.Null(LyricsTiming.DeriveEnd(lines, new WordRef(0, 1), Opt()));
        Assert.Equal(before, Snap(lines));
    }

    [Fact]
    public void DeriveEnd_uses_the_first_synced_word_after_even_across_lines()
    {
        // Hola@10000 con mundo y cruel sin marcar y Adiós@12000: 11500 < 12000.
        var lines = Song((10000, 10400), U, U, (12000, 13500));
        Assert.Equal(11500, LyricsTiming.DeriveEnd(lines, new WordRef(0, 0), Opt()));
        // Con Adiós@10500 el recorte vale 10500.
        lines = Song((10000, 10400), U, U, (10500, 11000));
        Assert.Equal(10500, LyricsTiming.DeriveEnd(lines, new WordRef(0, 0), Opt()));
    }

    [Theory]
    [InlineData(60000, 1500, 22100)]
    [InlineData(22000, 1500, 22000)]     // 22000 >= 20650: se recorta a la duración
    [InlineData(20600, 1500, 22100)]     // 20600 < 20650: la duración no recorta
    [InlineData(0, 300, 20900)]
    [InlineData(0, 100, 20900)]          // el tope 100 se sube a 300
    [InlineData(0, 10000, 30600)]
    [InlineData(0, 50000, 30600)]        // el tope 50000 se baja a 10000
    public void DeriveEnd_of_the_last_word_with_cap_and_duration(int duration, int cap, int expected)
    {
        var lines = E1();
        Assert.Equal(expected, LyricsTiming.DeriveEnd(lines, new WordRef(2, 1), new TimingOptions(duration, cap)));
    }

    // ---------- Clear ----------

    [Fact]
    public void ClearAll_counts_synced_words_and_is_idempotent()
    {
        var lines = E1();
        Assert.Equal(7, LyricsTiming.ClearAll(lines));
        AssertTimes(lines);
        Assert.Equal(0, LyricsTiming.ClearAll(lines));

        lines = Song((10000, 10400), U, (10900, 12000));
        Assert.Equal(2, LyricsTiming.ClearAll(lines));
        AssertTimes(lines);
        Assert.Equal(0, LyricsTiming.ClearAll(new List<LyricLine>()));
    }

    [Fact]
    public void ClearFrom_the_first_word_clears_everything_and_has_no_previous_to_fix()
    {
        var lines = E1();
        Assert.Equal(7, LyricsTiming.ClearFrom(lines, new WordRef(0, 0), Opt()));
        AssertTimes(lines);
    }

    [Fact]
    public void ClearFrom_in_the_middle_of_a_line_rederives_the_previous_end()
    {
        var lines = E1();
        // Se borran cruel..ya (5 sincronizadas). mundo: la siguiente (cruel) ya no está sincronizada: 10400 + 1500 = 11900.
        Assert.Equal(5, LyricsTiming.ClearFrom(lines, new WordRef(0, 2), Opt()));
        AssertTimes(lines, (10000, 10400), (10400, 11900));
    }

    [Fact]
    public void ClearFrom_with_nothing_synced_from_that_word_returns_zero_and_touches_nothing()
    {
        // Hola 10000-10400 con un fin "viejo" que no coincide con el derivado (11500).
        var lines = Song((10000, 10400));
        Assert.Equal(0, LyricsTiming.ClearFrom(lines, new WordRef(0, 1), Opt()));
        AssertTimes(lines, (10000, 10400));
    }

    [Fact]
    public void ClearFrom_starting_inside_a_hole_clears_the_synced_words_after_it()
    {
        var lines = Hole();
        // mundo está sin marcar; se borran las 5 sincronizadas posteriores. Hola: 10000 + 1500 = 11500.
        Assert.Equal(5, LyricsTiming.ClearFrom(lines, new WordRef(0, 1), Opt()));
        AssertTimes(lines, (10000, 11500));
    }

    [Fact]
    public void ClearFrom_the_last_word_rederives_the_end_of_its_neighbour()
    {
        var lines = E1();
        Assert.Equal(1, LyricsTiming.ClearFrom(lines, new WordRef(2, 1), Opt()));
        // Vuelve: la siguiente (ya) está sin marcar: 20000 + 1500 = 21500.
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21500));
    }

    [Fact]
    public void ClearFrom_uses_the_duration_of_the_options_for_the_previous_end()
    {
        var lines = E1();
        // Hola: 11500 recortado a la duración 10500 (10500 >= 10050).
        Assert.Equal(6, LyricsTiming.ClearFrom(lines, new WordRef(0, 1), Opt(10500)));
        AssertTimes(lines, (10000, 10500));
    }

    [Fact]
    public void ClearWord_on_an_unsynced_word_returns_false_and_changes_nothing()
    {
        var lines = Hole();
        var before = Snap(lines);
        Assert.False(LyricsTiming.ClearWord(lines, new WordRef(0, 1), Opt()));
        Assert.Equal(before, Snap(lines));
    }

    [Fact]
    public void ClearWord_first_word_has_no_previous()
    {
        var lines = E1();
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(0, 0), Opt()));
        AssertTimes(lines, U, (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
        Assert.False(LyricsTiming.ClearWord(lines, new WordRef(0, 0), Opt()));
    }

    [Fact]
    public void ClearWord_last_word_and_cross_line_neighbours()
    {
        var lines = E1();
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(2, 1), Opt()));
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21500));

        // luna: Adiós = min(12000 + 1500, Vuelve@20000) = 13500.
        lines = E1();
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(1, 1), Opt()));
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 13500), U, (20000, 20600), (20600, 22100));

        // Vuelve (otra frase): luna = min(12500 + 1500, ya@20600) = 14000.
        lines = E1();
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(2, 0), Opt()));
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), U, (20600, 22100));
    }

    [Fact]
    public void ClearWord_rederivation_is_clipped_by_the_duration()
    {
        var lines = E1();
        // Hola = min(11500, cruel@10900) = 10900, y luego la duración 10500 (10500 >= 10050).
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(0, 1), Opt(10500)));
        Assert.Equal(10500, lines[0].Words[0].EndMs);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 3)]
    [InlineData(0, -1)]
    [InlineData(1, 2)]
    public void Invalid_word_refs_throw_out_of_range(int line, int word)
    {
        var lines = E1();
        var bad = new WordRef(line, word);
        Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.DeriveEnd(lines, bad, Opt()));
        Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.ClearWord(lines, bad, Opt()));
        Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.ClearFrom(lines, bad, Opt()));
        Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.GetSyncedNeighbours(lines, bad));
        AssertTimes(lines, E1Final);
    }

    // ---------- Consultas ----------

    [Fact]
    public void Count_reports_totals()
    {
        var all = LyricsTiming.Count(E1());
        Assert.Equal(new TimingStats(7, 7), all);
        Assert.Equal(0, all.UnsyncedWords);
        Assert.True(all.IsComplete);

        var some = LyricsTiming.Count(Song((10000, 10400)));
        Assert.Equal(7, some.TotalWords);
        Assert.Equal(1, some.SyncedWords);
        Assert.Equal(6, some.UnsyncedWords);
        Assert.False(some.IsComplete);

        var empty = LyricsTiming.Count(new List<LyricLine>());
        Assert.Equal(0, empty.TotalWords);
        Assert.False(empty.IsComplete);
        Assert.False(LyricsTiming.Count(new List<LyricLine> { new() }).IsComplete);
    }

    [Fact]
    public void FindNextToMark_returns_the_first_unsynced_word()
    {
        Assert.Null(LyricsTiming.FindNextToMark(E1()));
        Assert.Null(LyricsTiming.FindNextToMark(new List<LyricLine>()));
        Assert.Equal(new WordRef(0, 1), LyricsTiming.FindNextToMark(Hole()));
        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindNextToMark(Song(U, (10400, 10900))));
    }

    [Theory]
    [InlineData(-5, -1, -1)]
    [InlineData(9999, -1, -1)]
    [InlineData(10000, 0, 0)]
    [InlineData(10399, 0, 0)]
    [InlineData(10400, 0, 1)]
    [InlineData(13999, 1, 1)]
    [InlineData(14000, -1, -1)]
    [InlineData(19999, -1, -1)]
    [InlineData(20000, 2, 0)]
    [InlineData(22099, 2, 1)]
    [InlineData(22100, -1, -1)]
    public void FindWordAt_is_start_inclusive_end_exclusive(int position, int line, int word)
    {
        WordRef? expected = line < 0 ? null : new WordRef(line, word);
        Assert.Equal(expected, LyricsTiming.FindWordAt(E1(), position));
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(10399, 0, 0)]
    [InlineData(10400, 0, 1)]
    [InlineData(13999, 1, 1)]
    [InlineData(14000, 2, 0)]
    [InlineData(22099, 2, 1)]
    [InlineData(22100, -1, -1)]
    public void FindFirstEndingAfter_needs_a_strictly_later_end(int position, int line, int word)
    {
        WordRef? expected = line < 0 ? null : new WordRef(line, word);
        Assert.Equal(expected, LyricsTiming.FindFirstEndingAfter(E1(), position));
    }

    [Fact]
    public void Find_functions_skip_unsynced_words()
    {
        var lines = Hole();
        Assert.Equal(new WordRef(0, 0), LyricsTiming.FindWordAt(lines, 10500));
        Assert.Equal(new WordRef(0, 2), LyricsTiming.FindFirstEndingAfter(lines, 10950));
        Assert.Null(LyricsTiming.FindWordAt(Song(), 10));
        Assert.Null(LyricsTiming.FindFirstEndingAfter(Song(), 10));
    }

    [Fact]
    public void GetSyncedNeighbours_cases()
    {
        var (p, n) = LyricsTiming.GetSyncedNeighbours(Hole(), new WordRef(0, 1));
        Assert.Equal(new WordRef(0, 0), p);
        Assert.Equal(new WordRef(0, 2), n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(E1(), new WordRef(0, 0));
        Assert.Null(p);
        Assert.Equal(new WordRef(0, 1), n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(E1(), new WordRef(0, 2));
        Assert.Equal(new WordRef(0, 1), p);
        Assert.Equal(new WordRef(1, 0), n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(E1(), new WordRef(2, 1));
        Assert.Equal(new WordRef(2, 0), p);
        Assert.Null(n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(Song(U, U, U, (12000, 13500)), new WordRef(0, 2));
        Assert.Null(p);
        Assert.Equal(new WordRef(1, 0), n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(Song((10000, 10400)), new WordRef(0, 2));
        Assert.Equal(new WordRef(0, 0), p);
        Assert.Null(n);

        (p, n) = LyricsTiming.GetSyncedNeighbours(Song(), new WordRef(1, 1));
        Assert.Null(p);
        Assert.Null(n);
    }

    // ---------- PlanStart ----------

    [Fact]
    public void PlanStart_with_everything_synced_has_nothing_to_mark()
    {
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NothingToMark, null, 0), LyricsTiming.PlanStart(E1(), 5000, true, Opt()));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NothingToMark, null, 0), LyricsTiming.PlanStart(new List<LyricLine>(), 5000, false, Opt()));
    }

    [Theory]
    [InlineData(59449, true, 59449)]
    [InlineData(59450, true, 59450)]   // 59450 + 500 = 59950 <= 59950
    [InlineData(59451, true, 8400)]
    [InlineData(-100, true, 0)]        // la posición se lleva a 0 y es usable
    [InlineData(-100, false, 8400)]
    [InlineData(59450, false, 8400)]
    public void PlanStart_usable_boundary_with_a_previous_word(int position, bool userChoice, int expected)
    {
        var lines = Song((10000, 10400), (10400, 11900));
        Assert.Equal(expected, LyricsTiming.PlanStart(lines, position, userChoice, Opt()).StartMs);
    }

    [Fact]
    public void PlanStart_with_unknown_duration_has_no_upper_bound()
    {
        var lines = Song((10000, 10400), (10400, 11900));
        Assert.Equal(100_000_000, LyricsTiming.PlanStart(lines, 100_000_000, true, Opt(0)).StartMs);
        Assert.Equal(123456, LyricsTiming.PlanStart(Song(), 123456, false, Opt(0)).StartMs);
        Assert.Equal(SyncStartOutcome.Ready, LyricsTiming.PlanStart(Sheet("Hola mundo", (59990, 61490)), 0, false, Opt(0)).Outcome);
    }

    [Fact]
    public void PlanStart_fresh_sheet_cases()
    {
        Assert.Equal(5000, LyricsTiming.PlanStart(Song(), 5000, false, Opt()).StartMs);
        Assert.Equal(0, LyricsTiming.PlanStart(Song(), -5, false, Opt()).StartMs);
        // 59800 + 500 > 59950: no usable, y sin p ni c: 0.
        Assert.Equal(0, LyricsTiming.PlanStart(Song(), 59800, false, Opt()).StartMs);
        Assert.Equal(0, LyricsTiming.PlanStart(Song(), 59451, true, Opt()).StartMs);
        Assert.Equal(59450, LyricsTiming.PlanStart(Song(), 59450, true, Opt()).StartMs);
    }

    [Fact]
    public void PlanStart_pre_roll_never_goes_below_zero_and_past_audio_end_is_reported()
    {
        Assert.Equal(0, LyricsTiming.PlanStart(Sheet("Hola mundo", (1500, 3000)), 9000, false, Opt()).StartMs);
        // lo = 60040 > end = 59950.
        var lines = Sheet("Hola mundo", (59990, 61490));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.PastAudioEnd, new WordRef(0, 1), 0), LyricsTiming.PlanStart(lines, 0, false, Opt(60000)));
    }

    [Fact]
    public void PlanStart_does_not_modify_the_sheet()
    {
        var lines = Hole();
        var before = Snap(lines);
        LyricsTiming.PlanStart(lines, 30000, true, Opt());
        Assert.Equal(before, Snap(lines));
    }

    // ---------- Ventana ----------

    [Theory]
    [InlineData(0, false)]
    [InlineData(10850, false)]
    [InlineData(10851, true)]
    [InlineData(int.MaxValue, true)]
    public void HasPassedMarkWindow_boundary_in_a_hole(int time, bool expected)
    {
        var lines = Song((10000, 10900), U, (10900, 12000));
        Assert.Equal(expected, LyricsTiming.HasPassedMarkWindow(lines, time));
    }

    [Fact]
    public void HasPassedMarkWindow_is_false_without_k_or_without_c()
    {
        Assert.False(LyricsTiming.HasPassedMarkWindow(E1(), int.MaxValue));
        Assert.False(LyricsTiming.HasPassedMarkWindow(Song((10000, 10400), (10400, 10900)), int.MaxValue));
        Assert.False(LyricsTiming.HasPassedMarkWindow(Song(), int.MaxValue));
        Assert.False(LyricsTiming.HasPassedMarkWindow(new List<LyricLine>(), 10));
        Assert.False(LyricsTiming.HasPassedMarkWindow(Hole(), -1));
    }

    [Fact]
    public void HasPassedMarkWindow_in_a_head_hole()
    {
        var lines = Song(U, U, U, (12000, 13500));
        Assert.False(LyricsTiming.HasPassedMarkWindow(lines, 11950));
        Assert.True(LyricsTiming.HasPassedMarkWindow(lines, 11951));
    }

    // ---------- Compensación ----------

    [Theory]
    [InlineData(1000, 19, 0, 1000)]
    [InlineData(1000, 20, 0, 980)]
    [InlineData(1000, 500, 0, 500)]
    [InlineData(1000, 501, 0, 1000)]
    [InlineData(1000, -5, 0, 1000)]
    [InlineData(1000, 0, -5, 1000)]
    [InlineData(1000, 0, 1000, 0)]
    [InlineData(5000, 0, 1001, 4000)]
    [InlineData(5000, 100, 200, 4700)]
    [InlineData(100, 500, 1000, 0)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(-10, 0, 0, 0)]
    [InlineData(int.MaxValue, 0, 0, int.MaxValue)]
    [InlineData(int.MaxValue, 500, 1000, int.MaxValue - 1500)]
    [InlineData(int.MinValue, 0, 0, 0)]
    [InlineData(int.MinValue, 500, 1000, 0)]
    [InlineData(3000, int.MaxValue, int.MaxValue, 2000)]
    [InlineData(3000, int.MinValue, int.MinValue, 3000)]
    public void CompensateMarkTime_table(int position, int queue, int latency, int expected)
    {
        Assert.Equal(expected, LyricsTiming.CompensateMarkTime(position, queue, latency));
    }

    [Theory]
    [InlineData(0L, 0)]
    [InlineData(15000L, 2)]      // 1,5 ms se redondea hacia fuera del cero
    [InlineData(14999L, 1)]
    [InlineData(25000L, 3)]      // 2,5 ms -> 3 (no redondeo bancario)
    [InlineData(5000L, 1)]       // 0,5 ms -> 1
    [InlineData(4999L, 0)]
    [InlineData(-50000L, 0)]     // negativo se lleva a 0
    [InlineData(30_000_000L, 3000)]
    public void ToMilliseconds_rounds_away_from_zero_and_clamps(long ticks, int expected)
    {
        Assert.Equal(expected, LyricsTiming.ToMilliseconds(TimeSpan.FromTicks(ticks)));
    }

    [Fact]
    public void ToMilliseconds_clamps_at_int_max()
    {
        Assert.Equal(int.MaxValue, LyricsTiming.ToMilliseconds(TimeSpan.MaxValue));
        Assert.Equal(int.MaxValue, LyricsTiming.ToMilliseconds(TimeSpan.FromTicks(int.MaxValue * 10000L + 5000L)));
        Assert.Equal(int.MaxValue, LyricsTiming.ToMilliseconds(TimeSpan.FromTicks(int.MaxValue * 10000L)));
        Assert.Equal(0, LyricsTiming.ToMilliseconds(TimeSpan.MinValue));
    }
}
