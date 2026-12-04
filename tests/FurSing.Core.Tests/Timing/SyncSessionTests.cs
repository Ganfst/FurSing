using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>Máquina de estados de una pasada de sincronización.</summary>
public sealed class SyncSessionTests
{
    private static List<LyricLine> HolaMundoSynced()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400);
        return lines;
    }

    [Fact]
    public void New_session_is_not_running_and_exposes_the_next_word()
    {
        var session = new SyncSession(Song(), Options(), 0);

        Assert.False(session.IsRunning);
        Assert.Equal(new WordRef(0, 0), session.NextWord);
    }

    [Fact]
    public void Constructor_and_methods_throw_for_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => new SyncSession(null!, Options(), 0));
        Assert.Throws<ArgumentNullException>(() => new SyncSession(Song(), null!, 0));
    }

    [Fact]
    public void E10_begin_tap_and_undo()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 0);

        var plan = session.Begin(10700, false);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), plan);
        Assert.True(session.IsRunning);

        Assert.Equal(MarkOutcome.TooCloseToPrevious, session.Tap(10460).Outcome);   // guarda armada
        var tap = session.Tap(10900);
        Assert.True(tap.IsAccepted);
        AssertWord(lines, 0, 2, 10900, 12400);
        AssertWord(lines, 0, 1, 10400, 10900);

        var undo = session.Undo();
        Assert.Equal(new SyncUndo(new WordRef(0, 2), 8900), undo);
        AssertWord(lines, 0, 1, 10400, 11900);
        AssertUnsynced(lines, 0, 2);

        var undoAgain = session.Undo();
        Assert.Equal(new SyncUndo(new WordRef(0, 1), 8400), undoAgain);
        AssertWord(lines, 0, 0, 10000, 11500);
        AssertUnsynced(lines, 0, 1);
    }

    [Fact]
    public void Undo_re_arms_the_resume_guard()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 0);
        session.Begin(10700, false);
        session.Tap(10900);   // acepta y desarma la guarda
        Assert.True(session.Tap(10950).IsAccepted);   // sin guarda: 10900 + 50
        session.Undo();

        Assert.Equal(MarkOutcome.TooCloseToPrevious, session.Tap(11000).Outcome);   // guarda armada de nuevo: 10900 + 150
        Assert.True(session.Tap(11050).IsAccepted);
    }

    [Fact]
    public void Accepted_tap_disarms_the_guard_and_a_rejection_leaves_it_as_it_was()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 0);
        session.Begin(10700, false);

        Assert.Equal(MarkOutcome.TooCloseToPrevious, session.Tap(10449).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, session.Tap(10549).Outcome);   // sigue armada
        Assert.True(session.Tap(10550).IsAccepted);
        Assert.True(session.Tap(10600).IsAccepted);                                  // desarmada: 10550 + 50
    }

    [Fact]
    public void Undo_can_undo_words_from_earlier_sessions_one_per_call_and_returns_null_at_the_start()
    {
        var lines = Song();
        MarkAll(lines, Options(), 1000, 2000);
        var session = new SyncSession(lines, Options(), 0);
        session.Begin(0, false);

        Assert.Equal(new SyncUndo(new WordRef(0, 1), 0), session.Undo());   // 2000 - 2000 = 0
        Assert.Equal(new SyncUndo(new WordRef(0, 0), 0), session.Undo());   // max(0, 1000 - 2000)
        var before = Snapshot(lines);

        Assert.Null(session.Undo());
        Assert.Equal(before, Snapshot(lines));
        Assert.True(session.IsRunning);
    }

    [Fact]
    public void Latency_is_subtracted_from_taps_and_clamped()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 150);
        session.Begin(10700, false);

        Assert.True(session.Tap(11050).IsAccepted);
        AssertWord(lines, 0, 2, 10900, 12400);

        var clamped = HolaMundoSynced();
        var heavy = new SyncSession(clamped, Options(), 5000);   // se limita a 1000
        heavy.Begin(10700, false);
        Assert.True(heavy.Tap(11900).IsAccepted);
        AssertWord(clamped, 0, 2, 10900, 12400);

        var negative = HolaMundoSynced();
        var none = new SyncSession(negative, Options(), -50);    // se limita a 0
        none.Begin(10700, false);
        Assert.True(none.Tap(10900).IsAccepted);
        AssertWord(negative, 0, 2, 10900, 12400);
    }

    [Fact]
    public void Queue_delay_is_subtracted_from_taps_when_in_range()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 100);
        session.Begin(10700, false);

        Assert.True(session.Tap(11100, queueDelayMs: 100).IsAccepted);   // 11100 - 100 - 100
        AssertWord(lines, 0, 2, 10900, 12400);
    }

    [Fact]
    public void Marking_the_last_unsynced_word_stops_the_session()
    {
        var lines = Song();
        MarkAll(lines, Options(), 10000, 10400, 10900, 12000, 12500, 20000);
        var session = new SyncSession(lines, Options(), 0);
        session.Begin(0, false);
        Assert.True(session.IsRunning);

        var tap = session.Tap(20600);

        Assert.True(tap.IsAccepted);
        Assert.False(session.IsRunning);
        Assert.Null(session.NextWord);
    }

    [Fact]
    public void Begin_that_is_not_ready_leaves_the_session_stopped()
    {
        var full = new SyncSession(SongE1Final(), Options(), 0);

        Assert.Equal(SyncStartOutcome.NothingToMark, full.Begin(0, false).Outcome);
        Assert.False(full.IsRunning);

        var lines = Song();
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1030;
        lines[0].Words[2].StartMs = 1060;
        lines[0].Words[2].EndMs = 1110;
        var noRoom = new SyncSession(lines, Options(), 0);
        Assert.Equal(SyncStartOutcome.NoRoom, noRoom.Begin(0, false).Outcome);
        Assert.False(noRoom.IsRunning);

        var past = Song();
        past[0].Words[0].StartMs = 1000;
        past[0].Words[0].EndMs = 1040;
        var pastEnd = new SyncSession(past, Options(durationMs: 1090), 0);
        Assert.Equal(SyncStartOutcome.PastAudioEnd, pastEnd.Begin(0, false).Outcome);
        Assert.False(pastEnd.IsRunning);
    }

    [Fact]
    public void Begin_while_running_throws()
    {
        var session = new SyncSession(Song(), Options(), 0);
        session.Begin(0, false);

        Assert.Throws<InvalidOperationException>(() => session.Begin(0, false));
    }

    [Fact]
    public void Tap_and_undo_when_not_running_throw()
    {
        var session = new SyncSession(Song(), Options(), 0);

        Assert.Throws<InvalidOperationException>(() => session.Tap(1000));
        Assert.Throws<InvalidOperationException>(() => session.Undo());

        session.Begin(0, false);
        session.Stop();
        Assert.Throws<InvalidOperationException>(() => session.Tap(1000));
        Assert.Throws<InvalidOperationException>(() => session.Undo());
    }

    [Fact]
    public void Stop_is_idempotent_and_allows_a_new_begin()
    {
        var session = new SyncSession(Song(), Options(), 0);
        session.Stop();
        session.Begin(0, false);

        session.Stop();
        session.Stop();

        Assert.False(session.IsRunning);
        Assert.Equal(SyncStartOutcome.Ready, session.Begin(0, false).Outcome);
        Assert.True(session.IsRunning);
    }

    [Fact]
    public void Begin_arms_the_guard_again_after_a_stop()
    {
        var lines = HolaMundoSynced();
        var session = new SyncSession(lines, Options(), 0);
        session.Begin(10700, false);
        session.Tap(10900);
        session.Stop();

        session.Begin(0, false);

        Assert.Equal(MarkOutcome.TooCloseToPrevious, session.Tap(11000).Outcome);
    }

    [Fact]
    public void HasPassedWindow_applies_the_latency_and_requires_a_running_session()
    {
        var lines = Song();
        lines[0].Words[2].StartMs = 12000;
        lines[0].Words[2].EndMs = 13500;
        var session = new SyncSession(lines, Options(), 200);

        Assert.False(session.HasPassedWindow(99999));   // detenida
        session.Begin(0, false);

        Assert.False(session.HasPassedWindow(12150));   // 12150 - 200 = 11950 = 12000 - 50: aún no
        Assert.True(session.HasPassedWindow(12151));
        Assert.False(session.HasPassedWindow(-500));
    }

    [Fact]
    public void NextWord_follows_the_lyrics_whether_or_not_the_session_runs()
    {
        var lines = Song();
        var session = new SyncSession(lines, Options(), 0);
        LyricsTiming.Mark(lines, 1000, Options());

        Assert.Equal(new WordRef(0, 1), session.NextWord);
    }
}
