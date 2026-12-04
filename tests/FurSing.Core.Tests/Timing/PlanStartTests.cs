using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>R-PLAN: desde dónde empezar a sincronizar.</summary>
public sealed class PlanStartTests
{
    private static List<LyricLine> HolaMundoSynced()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400);
        return lines;
    }

    [Fact]
    public void E7a_nothing_synced_starts_from_the_current_position()
    {
        var plan = LyricsTiming.PlanStart(Song(), 15000, false, Options());

        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 15000), plan);
    }

    [Fact]
    public void E7b_resume_goes_two_seconds_before_the_previous_word()
    {
        var plan = LyricsTiming.PlanStart(HolaMundoSynced(), 10700, false, Options());

        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), plan);
    }

    [Fact]
    public void E7c_a_usable_user_position_wins()
    {
        var plan = LyricsTiming.PlanStart(HolaMundoSynced(), 30000, true, Options());

        Assert.Equal(30000, plan.StartMs);
    }

    [Fact]
    public void E7d_an_unusable_user_position_falls_back_to_the_pre_roll()
    {
        var plan = LyricsTiming.PlanStart(HolaMundoSynced(), 59800, true, Options());

        Assert.Equal(8400, plan.StartMs);
    }

    [Fact]
    public void E7e_first_line_unsynced_with_a_later_synced_word_starts_at_zero()
    {
        var lines = Song();
        lines[1].Words[0].StartMs = 12000;
        lines[1].Words[0].EndMs = 13500;

        Assert.Equal(0, LyricsTiming.PlanStart(lines, 30000, false, Options()).StartMs);
        Assert.Equal(0, LyricsTiming.PlanStart(lines, 30000, true, Options()).StartMs);
    }

    [Fact]
    public void E7f_first_line_unsynced_user_position_before_the_next_synced_word_is_used()
    {
        var lines = Song();
        lines[1].Words[0].StartMs = 12000;
        lines[1].Words[0].EndMs = 13500;

        Assert.Equal(5000, LyricsTiming.PlanStart(lines, 5000, true, Options()).StartMs);
        Assert.Equal(0, LyricsTiming.PlanStart(lines, 5000, false, Options()).StartMs);
    }

    [Fact]
    public void E7g_duration_bounds_the_usable_range()
    {
        var options = Options(durationMs: 21000);
        var lines = Song();
        MarkAll(lines, options, 10000, 10400, 10900, 12000, 12500, 20000);

        var plan = LyricsTiming.PlanStart(lines, 0, false, options);

        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(2, 1), 18000), plan);
    }

    [Fact]
    public void Nothing_to_mark_when_everything_is_synced()
    {
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NothingToMark, null, 0), LyricsTiming.PlanStart(SongE1Final(), 0, true, Options()));
        Assert.Equal(SyncStartOutcome.NothingToMark, LyricsTiming.PlanStart([], 0, true, Options()).Outcome);
    }

    [Fact]
    public void Past_audio_end_when_the_next_word_no_longer_fits()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1040;

        Assert.Equal(new SyncStartPlan(SyncStartOutcome.PastAudioEnd, new WordRef(0, 1), 0), LyricsTiming.PlanStart(lines, 0, true, Options(durationMs: 1090)));
        Assert.Equal(SyncStartOutcome.Ready, LyricsTiming.PlanStart(lines, 0, true, Options(durationMs: 1100)).Outcome);
    }

    [Fact]
    public void No_room_is_checked_before_the_audio_end()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1030;
        lines[0].Words[2].StartMs = 1060;
        lines[0].Words[2].EndMs = 1110;

        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NoRoom, new WordRef(0, 1), 0), LyricsTiming.PlanStart(lines, 0, true, Options(durationMs: 500)));
    }

    [Fact]
    public void User_position_needs_at_least_500_ms_of_room()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 2000;
        lines[0].Words[2].StartMs = 5000;   // hi = 4950
        lines[0].Words[2].EndMs = 6500;

        Assert.Equal(4450, LyricsTiming.PlanStart(lines, 4450, true, Options()).StartMs);   // 4450 + 500 = 4950: usable
        Assert.Equal(0, LyricsTiming.PlanStart(lines, 4451, true, Options()).StartMs);      // no usable: máx(0, 1000 - 2000)
    }

    [Fact]
    public void Negative_position_counts_as_zero()
    {
        Assert.Equal(0, LyricsTiming.PlanStart(Song(), -300, true, Options()).StartMs);
    }

    [Fact]
    public void Pre_roll_never_goes_below_zero()
    {
        var lines = Song();
        lines[0].Words[0].StartMs = 1500;
        lines[0].Words[0].EndMs = 3000;

        Assert.Equal(0, LyricsTiming.PlanStart(lines, 0, false, Options()).StartMs);
    }

    [Fact]
    public void User_position_without_duration_is_always_usable_when_nothing_follows()
    {
        Assert.Equal(7_000_000, LyricsTiming.PlanStart(Song(), 7_000_000, true, Options(durationMs: 0)).StartMs);
    }

    [Fact]
    public void PlanStart_throws_for_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.PlanStart(null!, 0, false, Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.PlanStart(Song(), 0, false, null!));
    }

    [Fact]
    public void PlanStart_does_not_modify_the_lyrics()
    {
        var lines = HolaMundoSynced();
        var before = Snapshot(lines);

        LyricsTiming.PlanStart(lines, 30000, true, Options());

        Assert.Equal(before, Snapshot(lines));
    }
}
