using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>R-MARK y R-END: marcar la siguiente palabra.</summary>
public sealed class MarkTests
{
    [Fact]
    public void E1_full_pass_produces_the_documented_times()
    {
        var lines = Song();
        var options = Options();

        var results = FullPassMarks.Select(t => LyricsTiming.Mark(lines, t, options)).ToList();

        Assert.All(results, r => Assert.True(r.IsAccepted));
        AssertWord(lines, 0, 0, 10000, 10400);
        AssertWord(lines, 0, 1, 10400, 10900);
        AssertWord(lines, 0, 2, 10900, 12000);
        AssertWord(lines, 1, 0, 12000, 12500);
        AssertWord(lines, 1, 1, 12500, 14000);
        AssertWord(lines, 2, 0, 20000, 20600);
        AssertWord(lines, 2, 1, 20600, 22100);
        AssertNormalForm(lines);
    }

    [Fact]
    public void E1_intermediate_phrase_final_word_is_trimmed_by_the_next_mark_and_never_lengthened()
    {
        var lines = Song();
        var options = Options();
        MarkAll(lines, options, 10000, 10400, 10900);
        AssertWord(lines, 0, 2, 10900, 12400);

        MarkAll(lines, options, 12000);
        AssertWord(lines, 0, 2, 10900, 12000);

        MarkAll(lines, options, 12500, 20000);
        AssertWord(lines, 1, 1, 12500, 14000);   // la marca de otra frase no alarga el fin
    }

    [Fact]
    public void Accepted_result_reports_the_word_and_its_predecessor()
    {
        var lines = Song();
        var first = LyricsTiming.Mark(lines, 1000, Options());
        var second = LyricsTiming.Mark(lines, 1500, Options());

        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 0), null), first);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 1), new WordRef(0, 0)), second);
    }

    [Fact]
    public void Mark_with_negative_time_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LyricsTiming.Mark(Song(), -1, Options()));
    }

    [Fact]
    public void Mark_throws_for_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Mark(null!, 0, Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Mark(Song(), 0, null!));
    }

    [Fact]
    public void Nothing_to_mark_when_everything_is_synced_or_there_are_no_words()
    {
        var full = SongE1Final();
        var before = Snapshot(full);

        Assert.Equal(new MarkResult(MarkOutcome.NothingToMark, null, null), LyricsTiming.Mark(full, 30000, Options()));
        Assert.Equal(before, Snapshot(full));
        Assert.Equal(MarkOutcome.NothingToMark, LyricsTiming.Mark([], 0, Options()).Outcome);
        Assert.Equal(MarkOutcome.NothingToMark, LyricsTiming.Mark([new LyricLine()], 0, Options()).Outcome);
    }

    [Fact]
    public void First_word_can_be_marked_at_zero()
    {
        var lines = Song();

        Assert.True(LyricsTiming.Mark(lines, 0, Options()).IsAccepted);
        AssertWord(lines, 0, 0, 0, 1500);
    }

    [Fact]
    public void E2_minimum_gap_to_the_previous_word()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000);
        var before = Snapshot(lines);

        var rejected = LyricsTiming.Mark(lines, 10049, Options());

        Assert.Equal(new MarkResult(MarkOutcome.TooCloseToPrevious, new WordRef(0, 1), null), rejected);
        Assert.Equal(before, Snapshot(lines));
        Assert.True(LyricsTiming.Mark(lines, 10050, Options()).IsAccepted);
    }

    [Fact]
    public void E3_audio_end_rejects_and_clips_the_derived_end()
    {
        var options = Options(durationMs: 21000);
        var lines = Song();
        MarkAll(lines, options, 10000, 10400, 10900, 12000, 12500, 20000);
        var before = Snapshot(lines);

        var rejected = LyricsTiming.Mark(lines, 20990, options);

        Assert.Equal(MarkOutcome.PastAudioEnd, rejected.Outcome);
        Assert.Equal(before, Snapshot(lines));
        Assert.True(LyricsTiming.Mark(lines, 20950, options).IsAccepted);
        AssertWord(lines, 2, 1, 20950, 21000);
    }

    [Fact]
    public void Audio_end_boundary_is_duration_minus_fifty()
    {
        var options = Options(durationMs: 5000);

        Assert.Equal(MarkOutcome.PastAudioEnd, LyricsTiming.Mark(Song(), 4951, options).Outcome);
        var lines = Song();
        Assert.True(LyricsTiming.Mark(lines, 4950, options).IsAccepted);
        AssertWord(lines, 0, 0, 4950, 5000);
    }

    [Fact]
    public void Unknown_duration_never_rejects_for_audio_end()
    {
        var lines = Song();

        Assert.True(LyricsTiming.Mark(lines, 5_000_000, Options(durationMs: 0)).IsAccepted);
        AssertWord(lines, 0, 0, 5_000_000, 5_001_500);
    }

    [Fact]
    public void E4_hole_between_two_synced_words()
    {
        var lines = SongE1Final();
        lines[0].Words[0].EndMs = 10900;
        lines[0].Words[1].StartMs = null;
        lines[0].Words[1].EndMs = null;
        var before = Snapshot(lines);

        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(lines, 10010, Options()).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToNext, LyricsTiming.Mark(lines, 10890, Options()).Outcome);
        Assert.Equal(before, Snapshot(lines));

        var accepted = LyricsTiming.Mark(lines, 10400, Options());

        Assert.True(accepted.IsAccepted);
        AssertWord(lines, 0, 1, 10400, 10900);
        AssertWord(lines, 0, 0, 10000, 10400);
        Assert.Null(LyricsTiming.FindNextToMark(lines));
        AssertNormalForm(lines);
    }

    [Fact]
    public void Hole_boundaries_are_inclusive()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());   // Hola 10000-11500, hueco hasta cruel@10900
        // Hola 10000 -> lo = 10050; cruel 10900 -> hi = 10850.
        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(lines, 10049, Options()).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToNext, LyricsTiming.Mark(lines, 10851, Options()).Outcome);
        Assert.True(LyricsTiming.Mark(Clone(lines), 10850, Options()).IsAccepted);
        Assert.True(LyricsTiming.Mark(lines, 10050, Options()).IsAccepted);
    }

    [Fact]
    public void Too_close_to_previous_is_checked_before_too_close_to_next()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearWord(lines, new WordRef(0, 1), Options());

        // 10000 es menor que lo y, a la vez, menor que hiNext: manda lo.
        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(lines, 0, Options()).Outcome);
    }

    [Fact]
    public void Too_close_to_next_is_checked_before_past_audio_end()
    {
        var options = Options(durationMs: 10_000);
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1500;
        lines[0].Words[2].StartMs = 9980;     // anómalo respecto a la duración, pero sirve para ordenar las comprobaciones
        lines[0].Words[2].EndMs = 9990;

        // hiNext = 9930, hiEnd = 9950: 9940 supera hiNext y no hiEnd; 9960 supera ambos y manda hiNext.
        Assert.Equal(MarkOutcome.TooCloseToNext, LyricsTiming.Mark(lines, 9960, options).Outcome);
    }

    [Fact]
    public void E5_resume_guard()
    {
        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(TwoMarked(), 10460, Options(), resumeGuard: true).Outcome);
        Assert.True(LyricsTiming.Mark(TwoMarked(), 10460, Options()).IsAccepted);
        Assert.True(LyricsTiming.Mark(TwoMarked(), 10550, Options(), resumeGuard: true).IsAccepted);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(TwoMarked(), 10549, Options(), resumeGuard: true).Outcome);
    }

    [Fact]
    public void Resume_guard_is_ignored_when_it_would_not_fit_before_the_next_word()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1100;
        lines[0].Words[2].StartMs = 1150;   // hiNext = 1100, guarda = 1150 > hiNext: se ignora
        lines[0].Words[2].EndMs = 2650;

        var result = LyricsTiming.Mark(lines, 1050, Options(), resumeGuard: true);

        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void Resume_guard_is_ignored_when_it_would_not_fit_before_the_audio_end()
    {
        var options = Options(durationMs: 1200);
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1200;

        // guarda = 1150 <= hiEnd = 1150: se aplica
        Assert.Equal(MarkOutcome.TooCloseToPrevious, LyricsTiming.Mark(Clone(lines), 1100, options, resumeGuard: true).Outcome);

        var tight = Options(durationMs: 1140);
        lines[0].Words[0].EndMs = 1140;
        // hiEnd = 1090 < guarda = 1150: se ignora y manda lo = 1050
        Assert.True(LyricsTiming.Mark(lines, 1060, tight, resumeGuard: true).IsAccepted);
    }

    [Fact]
    public void Resume_guard_has_no_effect_without_a_previous_word()
    {
        var lines = Song();

        Assert.True(LyricsTiming.Mark(lines, 0, Options(), resumeGuard: true).IsAccepted);
    }

    [Fact]
    public void E6_no_room_between_neighbours()
    {
        var lines = LyricsParser_Abc();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1030;
        lines[0].Words[2].StartMs = 1060;
        lines[0].Words[2].EndMs = 1110;
        var before = Snapshot(lines);

        var result = LyricsTiming.Mark(lines, 1030, Options());

        Assert.Equal(new MarkResult(MarkOutcome.NoRoom, new WordRef(0, 1), null), result);
        Assert.Equal(before, Snapshot(lines));
        Assert.Equal(SyncStartOutcome.NoRoom, LyricsTiming.PlanStart(lines, 0, false, Options()).Outcome);
    }

    [Fact]
    public void No_room_is_reported_even_with_the_resume_guard()
    {
        var lines = LyricsParser_Abc();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1030;
        lines[0].Words[2].StartMs = 1060;
        lines[0].Words[2].EndMs = 1110;

        Assert.Equal(MarkOutcome.NoRoom, LyricsTiming.Mark(lines, 5000, Options(), resumeGuard: true).Outcome);
    }

    [Fact]
    public void Exactly_fifty_ms_on_both_sides_is_room_for_one_mark()
    {
        var lines = LyricsParser_Abc();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1100;
        lines[0].Words[2].StartMs = 1100;
        lines[0].Words[2].EndMs = 1150;

        var result = LyricsTiming.Mark(lines, 1050, Options());

        Assert.True(result.IsAccepted);
        AssertWord(lines, 0, 1, 1050, 1100);
        AssertWord(lines, 0, 0, 1000, 1050);
        AssertNormalForm(lines);
    }

    [Fact]
    public void Mark_in_another_line_only_trims_the_previous_end()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400, 10900, 12000, 12500);
        // luna 12500-14000. Una marca posterior a su fin no lo alarga.
        MarkAll(lines, Options(), 20000);
        AssertWord(lines, 1, 1, 12500, 14000);
    }

    [Fact]
    public void Mark_in_another_line_trims_the_previous_end_when_the_mark_comes_early()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400, 10900, 12000, 12500);

        MarkAll(lines, Options(), 13000);

        AssertWord(lines, 1, 1, 12500, 13000);
    }

    [Fact]
    public void Mark_in_another_line_gives_a_null_previous_end_the_mark_time()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1100;
        lines[0].Words[1].StartMs = 1100;
        lines[0].Words[1].EndMs = 1200;
        lines[0].Words[2].StartMs = 1200;
        lines[0].Words[2].EndMs = null;   // entrada fuera de la forma normal (N1)

        var result = LyricsTiming.Mark(lines, 5000, Options());

        Assert.True(result.IsAccepted);
        AssertWord(lines, 0, 2, 1200, 5000);
    }

    [Fact]
    public void Accepted_mark_changes_only_the_word_and_the_previous_end()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearFrom(lines, new WordRef(1, 0), Options());
        var before = Clone(lines);

        LyricsTiming.Mark(lines, 12000, Options());

        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
            {
                var isMarked = l == 1 && w == 0;
                var isPrevious = l == 0 && w == 2;
                if (!isMarked && !isPrevious)
                    Assert.Equal((before[l].Words[w].StartMs, before[l].Words[w].EndMs), (lines[l].Words[w].StartMs, lines[l].Words[w].EndMs));
            }
        }
    }

    [Fact]
    public void Zero_word_lines_are_skipped()
    {
        var lines = Song();
        lines.Insert(1, new LyricLine());
        lines.Insert(0, new LyricLine());

        var first = LyricsTiming.Mark(lines, 1000, Options());
        var second = LyricsTiming.Mark(lines, 1500, Options());
        var third = LyricsTiming.Mark(lines, 2000, Options());
        var fourth = LyricsTiming.Mark(lines, 5000, Options());

        Assert.Equal(new WordRef(1, 0), first.Word);
        Assert.Equal(new WordRef(1, 2), third.Word);
        Assert.Equal(new WordRef(3, 0), fourth.Word);   // la frase 2 está vacía: la siguiente palabra es (3,0)
        Assert.Equal(new WordRef(1, 2), fourth.Previous);
        AssertWord(lines, 1, 2, 2000, 3500);
        Assert.Equal(new WordRef(1, 0), first.Word);
        Assert.Equal(new WordRef(1, 1), second.Word);
    }

    private static List<LyricLine> TwoMarked()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400);
        return lines;
    }

    private static List<LyricLine> LyricsParser_Abc() => FurSing.Core.Lyrics.LyricsParser.Parse("A B C");
}
