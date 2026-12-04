using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Casos adversos de <c>LyricsTiming.Mark</c>: límites exactos, orden de comprobaciones, extremos y huecos.</summary>
public class AdversarialMarkTests
{
    private static LyricLine L(params string[] words) => new() { Words = words.Select(w => new LyricWord { Text = w }).ToList() };

    private static List<LyricLine> Hole() => Song((10000, 10900), U, (10900, 12000));

    [Theory]
    [InlineData(0, MarkOutcome.TooCloseToPrevious)]
    [InlineData(10049, MarkOutcome.TooCloseToPrevious)]
    [InlineData(10050, MarkOutcome.Accepted)]
    [InlineData(10051, MarkOutcome.Accepted)]
    [InlineData(10849, MarkOutcome.Accepted)]
    [InlineData(10850, MarkOutcome.Accepted)]
    [InlineData(10851, MarkOutcome.TooCloseToNext)]
    [InlineData(int.MaxValue, MarkOutcome.TooCloseToNext)]
    public void Hole_window_boundaries_lo_and_hi(int time, MarkOutcome expected)
    {
        // lo = 10000 + 50 = 10050; hiNext = 10900 - 50 = 10850.
        var lines = Hole();
        var before = Snap(lines);
        var r = Mark(lines, time);
        Assert.Equal(expected, r.Outcome);
        if (!r.IsAccepted)
            Assert.Equal(before, Snap(lines));
        else
            NormalForm.AssertHolds(lines);
    }

    [Theory]
    [InlineData(20949, true)]
    [InlineData(20950, true)]
    [InlineData(20951, false)]
    [InlineData(int.MaxValue, false)]
    public void Audio_end_boundary_with_known_duration(int time, bool accepted)
    {
        // hiEnd = 21000 - 50 = 20950 y no hay siguiente sincronizada.
        var lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));
        var r = Mark(lines, time, Opt(21000));
        Assert.Equal(accepted ? MarkOutcome.Accepted : MarkOutcome.PastAudioEnd, r.Outcome);
    }

    [Fact]
    public void Negative_time_throws_even_without_anything_to_mark()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mark(new List<LyricLine>(), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mark(Song(), int.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mark(Song(E1Final), -1));
    }

    [Fact]
    public void Empty_sheet_or_only_empty_lines_has_nothing_to_mark()
    {
        Assert.Equal(new MarkResult(MarkOutcome.NothingToMark, null, null), Mark(new List<LyricLine>(), 100));
        Assert.Equal(new MarkResult(MarkOutcome.NothingToMark, null, null), Mark(new List<LyricLine> { L(), L() }, 100));
    }

    [Fact]
    public void Unknown_duration_places_no_upper_limit()
    {
        var lines = Song();
        Assert.True(Mark(lines, 1_000_000_000, Opt(0)).IsAccepted);
        // Hola = 1_000_000_000 + 1500 (cap por defecto).
        AssertTimes(lines, (1_000_000_000, 1_000_001_500));
    }

    [Fact]
    public void Check_order_is_previous_then_next_then_audio_end()
    {
        // Duración 11000: hiEnd = 10950. En el hueco lo = 10050, hiNext = 10850.
        var o = Opt(11000);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, Mark(Hole(), 10040, o).Outcome);
        Assert.Equal(MarkOutcome.Accepted, Mark(Hole(), 10850, o).Outcome);
        // 10960 supera hiNext y hiEnd: se informa primero TooCloseToNext.
        Assert.Equal(MarkOutcome.TooCloseToNext, Mark(Hole(), 10960, o).Outcome);

        // Con hiEnd por debajo de hiNext solo se informa PastAudioEnd si no supera hiNext.
        var lines = Hole();
        Assert.Equal(MarkOutcome.PastAudioEnd, Mark(lines, 10500, Opt(10200)).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToNext, Mark(lines, 10860, Opt(10200)).Outcome);
    }

    [Fact]
    public void Previous_check_wins_over_audio_end_when_both_apply()
    {
        // Hola@20960 termina en 21010 (más allá de la duración). lo = 21010, hiEnd = 20950.
        var lines = Sheet("Hola mundo", (20960, 21010));
        Assert.Equal(MarkOutcome.TooCloseToPrevious, Mark(lines, 20990, Opt(21000)).Outcome);
        Assert.Equal(MarkOutcome.PastAudioEnd, Mark(lines, 21500, Opt(21000)).Outcome);
        Assert.Equal(SyncStartOutcome.PastAudioEnd, LyricsTiming.PlanStart(lines, 0, false, Opt(21000)).Outcome);
    }

    [Theory]
    [InlineData(1100, 1050, MarkOutcome.Accepted)]
    [InlineData(1099, 1050, MarkOutcome.NoRoom)]
    public void No_room_exact_boundary(int cStart, int time, MarkOutcome expected)
    {
        // A@1000, B sin marcar, C@cStart: lo = 1050, hiNext = cStart - 50. NoRoom exactamente cuando hiNext < lo.
        var lines = Sheet("A B C", (1000, cStart), U, (cStart, cStart + 1500));
        Assert.Equal(expected, Mark(lines, time).Outcome);
    }

    [Fact]
    public void No_room_wins_over_every_other_check_and_over_the_guard()
    {
        var lines = Sheet("A B C", (1000, 1060), U, (1060, 2560));
        foreach (var t in new[] { 0, 1010, 1050, 5000, int.MaxValue })
        {
            Assert.Equal(MarkOutcome.NoRoom, Mark(lines, t).Outcome);
            Assert.Equal(MarkOutcome.NoRoom, Mark(lines, t, Opt(1100), true).Outcome);
        }
    }

    [Fact]
    public void Next_synced_start_closer_than_50_to_previous_start_leaves_no_room_even_for_first_word()
    {
        // Hola sin marcar (k), mundo@10 (c): hiNext = -40 < lo = 0.
        var lines = Sheet("Hola mundo", U, (10, 1510));
        Assert.Equal(MarkOutcome.NoRoom, Mark(lines, 5).Outcome);
        Assert.Equal(SyncStartOutcome.NoRoom, LyricsTiming.PlanStart(lines, 5, true, Opt()).Outcome);
    }

    [Fact]
    public void Guard_is_ignored_when_it_would_pass_the_next_synced_start()
    {
        // Hola@10000, cruel@10100: hiNext = 10050 = lo; g = 10150 > hiNext: se ignora la guarda.
        var lines = Sheet("Hola mundo cruel", (10000, 10100), U, (10100, 11600));
        Assert.True(Mark(lines, 10050, Opt(), true).IsAccepted);
        AssertTimes(lines, (10000, 10050), (10050, 10100), (10100, 11600));
    }

    [Theory]
    [InlineData(10149, MarkOutcome.TooCloseToPrevious)]
    [InlineData(10150, MarkOutcome.Accepted)]
    public void Guard_exactly_at_the_next_limit_is_applied(int time, MarkOutcome expected)
    {
        // cruel@10250: hiNext = 10200, g = 10150 <= hiNext: lo pasa a 10150.
        var lines = Sheet("Hola mundo cruel", (10000, 10100), U, (10250, 11750));
        Assert.Equal(expected, Mark(lines, time, Opt(), true).Outcome);
    }

    [Fact]
    public void Guard_is_ignored_when_it_would_pass_the_audio_end_and_applied_when_it_fits()
    {
        // Duración 10100: hiEnd = 10050 < g = 10150: guarda ignorada, vale 10050.
        var lines = Sheet("Hola mundo cruel", (10000, 11500));
        Assert.True(Mark(lines, 10050, Opt(10100), true).IsAccepted);
        // mundo = min(10050 + 1500, 10100) = 10100 (10100 >= 10100).
        AssertTimes(lines, (10000, 10050), (10050, 10100));

        // Duración 10200: hiEnd = 10150 = g: se aplica la guarda.
        lines = Sheet("Hola mundo cruel", (10000, 11500));
        Assert.Equal(MarkOutcome.TooCloseToPrevious, Mark(lines, 10149, Opt(10200), true).Outcome);
        Assert.True(Mark(lines, 10150, Opt(10200), true).IsAccepted);
    }

    [Fact]
    public void Guard_without_previous_word_does_nothing()
    {
        var lines = Song();
        Assert.True(Mark(lines, 0, Opt(), true).IsAccepted);
    }

    [Fact]
    public void Same_line_previous_end_is_set_to_the_time_even_when_that_lengthens_it()
    {
        // Hola 10000-10100 y se marca mundo@10400 en la misma frase: Hola pasa a terminar en 10400.
        var lines = Sheet("Hola mundo", (10000, 10100));
        Assert.True(Mark(lines, 10400).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 11900));
    }

    [Fact]
    public void Previous_in_another_line_is_only_trimmed_never_lengthened()
    {
        (int? S, int? E)[] prefix = [(10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000)];

        var lines = Song(prefix);
        Assert.True(Mark(lines, 13000).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (13000, 14500));

        lines = Song(prefix);
        Assert.True(Mark(lines, 15000).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (15000, 16500));
    }

    [Fact]
    public void Previous_in_another_line_with_null_end_counts_as_the_time()
    {
        var lines = Song(prefixWithNullEnd());
        var r = Mark(lines, 20000);
        Assert.True(r.IsAccepted);
        Assert.Equal(12500, lines[1].Words[1].StartMs);
        Assert.Equal(20000, lines[1].Words[1].EndMs);

        static (int? S, int? E)[] prefixWithNullEnd() =>
            [(10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, null)];
    }

    [Fact]
    public void Accepted_mark_touches_only_k_and_the_end_of_p()
    {
        var lines = Hole();
        var before = Snap(lines);
        Assert.True(Mark(lines, 10400).IsAccepted);
        var after = Snap(lines);
        // Solo cambian la palabra 0 (fin) y la 1 (inicio y fin); la 2 (c) queda intacta.
        Assert.Equal(before[2], after[2]);
        Assert.Equal<(int?, int?)>((10000, 10400), (after[0].Start, after[0].End));
        Assert.Equal<(int?, int?)>((10400, 10900), (after[1].Start, after[1].End));
    }

    [Fact]
    public void Zero_word_lines_between_lines_are_skipped_by_mark()
    {
        var lines = new List<LyricLine> { L("A"), L(), L(), L("B", "C"), L() };
        var r = Mark(lines, 100);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 0), null), r);
        r = Mark(lines, 200);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(3, 0), new WordRef(0, 0)), r);
        // A (otra frase): min(100 + 1500, 200) = 200. B: siguiente C sin marcar: 200 + 1500.
        Assert.Equal<(int?, int?)>((100, 200), (lines[0].Words[0].StartMs, lines[0].Words[0].EndMs));
        Assert.Equal<(int?, int?)>((200, 1700), (lines[3].Words[0].StartMs, lines[3].Words[0].EndMs));
        r = Mark(lines, 300);
        Assert.Equal(new WordRef(3, 1), r.Word);
        Assert.Null(LyricsTiming.FindNextToMark(lines));
        NormalForm.AssertHolds(lines);
    }

    [Fact]
    public void Single_word_with_cap_and_duration_limits()
    {
        var lines = Sheet("Solo");
        Assert.True(Mark(lines, 1000, Opt(0, 100)).IsAccepted);
        AssertTimes(lines, (1000, 1300));       // cap 100 -> 300

        lines = Sheet("Solo");
        Assert.True(Mark(lines, 1000, Opt(0, 99999)).IsAccepted);
        AssertTimes(lines, (1000, 11000));      // cap 99999 -> 10000

        lines = Sheet("Solo");
        Assert.True(Mark(lines, 59950, Opt(60000)).IsAccepted);
        AssertTimes(lines, (59950, 60000));

        lines = Sheet("Solo");
        Assert.Equal(MarkOutcome.PastAudioEnd, Mark(lines, 59951, Opt(60000)).Outcome);
        AssertTimes(lines);
    }

    [Fact]
    public void Timing_options_clamp_values()
    {
        Assert.Equal(300, new TimingOptions(0, 299).PhraseEndCapMs);
        Assert.Equal(300, new TimingOptions(0, int.MinValue).PhraseEndCapMs);
        Assert.Equal(300, new TimingOptions(0, 300).PhraseEndCapMs);
        Assert.Equal(10000, new TimingOptions(0, 10000).PhraseEndCapMs);
        Assert.Equal(10000, new TimingOptions(0, 10001).PhraseEndCapMs);
        Assert.Equal(1500, new TimingOptions(5).PhraseEndCapMs);
        Assert.Equal(0, new TimingOptions(-5).DurationMs);
        Assert.Equal(int.MaxValue, new TimingOptions(int.MaxValue).DurationMs);
    }

    [Fact]
    public void Hole_of_three_words_is_filled_one_by_one_and_each_end_is_the_next_start()
    {
        var lines = Sheet("Hola h1 h2 h3 cruel", (10000, 10900), U, U, U, (10900, 12400));
        foreach (var t in new[] { 10100, 10200, 10300 })
            Assert.True(Mark(lines, t).IsAccepted);
        AssertTimes(lines, (10000, 10100), (10100, 10200), (10200, 10300), (10300, 10900), (10900, 12400));
    }

    [Fact]
    public void Hole_of_two_words_dead_end_after_marking_the_first_at_the_limit()
    {
        var lines = Sheet("Hola h1 h2 cruel", (10000, 10900), U, U, (10900, 12400));
        Assert.True(Mark(lines, 10850).IsAccepted);
        // h2: lo = 10900, hiNext = 10850: no hay hueco.
        var r = Mark(lines, 10900);
        Assert.Equal(new MarkResult(MarkOutcome.NoRoom, new WordRef(0, 2), null), r);
        Assert.Equal(SyncStartOutcome.NoRoom, LyricsTiming.PlanStart(lines, 0, false, Opt()).Outcome);
    }

    [Fact]
    public void Hole_at_the_head_accepts_zero_and_the_limit_but_not_beyond()
    {
        (int? S, int? E)[] head = [U, U, U, (12000, 13500)];
        var lines = Song(head);
        Assert.True(Mark(lines, 0).IsAccepted);
        // Hola = min(0 + 1500, Adiós@12000) = 1500.
        AssertTimes(lines, (0, 1500), U, U, (12000, 13500));

        lines = Song(head);
        Assert.True(Mark(lines, 11950).IsAccepted);
        lines = Song(head);
        Assert.Equal(MarkOutcome.TooCloseToNext, Mark(lines, 11951).Outcome);
    }

    [Fact]
    public void Times_near_int_max_do_not_overflow()
    {
        // Sin duración, el inicio cabe en un int; el fin derivado teórico (inicio + tope) no cabe.
        var lines = Song();
        var r = Mark(lines, int.MaxValue - 100, Opt(0));
        Assert.True(r.IsAccepted);
        var hola = lines[0].Words[0];
        Assert.Equal(int.MaxValue - 100, hola.StartMs);
        Assert.True(hola.EndMs >= hola.StartMs + 50, $"fin desbordado: {hola.EndMs}");
        NormalForm.AssertHolds(lines);
    }

    [Fact]
    public void Previous_start_plus_50_beyond_int_max_rejects_every_time()
    {
        // lo = (int.MaxValue - 20) + 50 > int.MaxValue: ningún tiempo puede alcanzarlo.
        var lines = Sheet("Hola mundo", (int.MaxValue - 20, int.MaxValue));
        Assert.Equal(MarkOutcome.TooCloseToPrevious, Mark(lines, int.MaxValue, Opt(0)).Outcome);
    }

    [Fact]
    public void Plan_start_near_int_max_respects_the_upper_bound()
    {
        // Sin duración ni siguiente sincronizada: hi sin límite, la posición es usable.
        Assert.Equal(int.MaxValue, LyricsTiming.PlanStart(Song(), int.MaxValue, true, Opt(0)).StartMs);
        // Con duración 60000: hi = 59950, la posición no es usable (no debe desbordar a negativo).
        Assert.Equal(0, LyricsTiming.PlanStart(Song(), int.MaxValue - 100, true, Opt(60000)).StartMs);
    }
}
