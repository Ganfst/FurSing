using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Casos adversos de <c>SyncSession</c>: mal uso, guarda, latencia, retardo de cola, ventana y deshacer.</summary>
public class AdversarialSessionTests
{
    private static List<LyricLine> AfterMundo() => Song((10000, 10400), (10400, 11900));

    private static List<LyricLine> FiveSynced() => Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000));

    [Fact]
    public void New_session_is_stopped_and_reports_the_next_word()
    {
        var s = new SyncSession(AfterMundo(), Opt(), 0);
        Assert.False(s.IsRunning);
        Assert.Equal(new WordRef(0, 2), s.NextWord);
        Assert.Null(new SyncSession(Song(E1Final), Opt(), 0).NextWord);
        Assert.Null(new SyncSession(new List<LyricLine>(), Opt(), 0).NextWord);
    }

    [Fact]
    public void Tap_and_undo_before_begin_throw()
    {
        var s = new SyncSession(AfterMundo(), Opt(), 0);
        Assert.Throws<InvalidOperationException>(() => s.Tap(10000));
        Assert.Throws<InvalidOperationException>(() => s.Undo());
        Assert.False(s.HasPassedWindow(1_000_000));
    }

    [Fact]
    public void Begin_twice_throws_and_stop_allows_a_new_begin()
    {
        var s = new SyncSession(AfterMundo(), Opt(), 0);
        Assert.Equal(SyncStartOutcome.Ready, s.Begin(0, false).Outcome);
        Assert.Throws<InvalidOperationException>(() => s.Begin(0, false));
        s.Stop();
        s.Stop();
        Assert.False(s.IsRunning);
        Assert.Throws<InvalidOperationException>(() => s.Tap(10900));
        Assert.Throws<InvalidOperationException>(() => s.Undo());
        Assert.Equal(SyncStartOutcome.Ready, s.Begin(0, false).Outcome);
        Assert.True(s.IsRunning);
    }

    [Fact]
    public void Begin_with_a_non_ready_outcome_leaves_the_session_stopped()
    {
        var done = new SyncSession(Song(E1Final), Opt(), 0);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NothingToMark, null, 0), done.Begin(0, false));
        Assert.False(done.IsRunning);

        var noRoom = new SyncSession(Sheet("A B C", (1000, 1060), U, (1060, 2560)), Opt(), 0);
        Assert.Equal(SyncStartOutcome.NoRoom, noRoom.Begin(0, false).Outcome);
        Assert.False(noRoom.IsRunning);
        // Tras un Begin fallido otro Begin no lanza.
        Assert.Equal(SyncStartOutcome.NoRoom, noRoom.Begin(0, false).Outcome);

        var past = new SyncSession(Sheet("Hola mundo", (59990, 61490)), Opt(60000), 0);
        Assert.Equal(SyncStartOutcome.PastAudioEnd, past.Begin(0, false).Outcome);
        Assert.False(past.IsRunning);
    }

    [Fact]
    public void Begin_returns_exactly_the_plan_of_PlanStart()
    {
        var lines = AfterMundo();
        var expected = LyricsTiming.PlanStart(lines, 33333, true, Opt());
        Assert.Equal(expected, new SyncSession(lines, Opt(), 0).Begin(33333, true));
    }

    [Fact]
    public void Rejected_taps_keep_the_guard_and_an_accepted_one_disarms_it()
    {
        var lines = AfterMundo();
        var s = new SyncSession(lines, Opt(), 0);
        s.Begin(10700, false);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10460).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10470).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10549).Outcome);
        // g = 10550: se acepta justo en la guarda.
        Assert.True(s.Tap(10550).IsAccepted);
        // Guarda desarmada: Adiós solo necesita 10550 + 50 = 10600 (con guarda necesitaría 10700).
        Assert.True(s.Tap(10600).IsAccepted);
        Assert.Equal(10600, lines[1].Words[0].StartMs);
    }

    [Fact]
    public void Undo_rearms_the_guard()
    {
        var lines = AfterMundo();
        var s = new SyncSession(lines, Opt(), 0);
        Assert.Equal(0, s.Begin(0, true).StartMs);
        // Guarda armada: g = 10400 + 150 = 10550. 10600 vale: cruel@10600, la guarda se desarma.
        Assert.True(s.Tap(10600).IsAccepted);
        Assert.NotNull(s.Undo());
        // Tras deshacer vuelve a estar armada: 10500 (>= 10450) se rechaza y 10550 se acepta.
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10500).Outcome);
        Assert.True(s.Tap(10550).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10550), (10550, 12050));
    }

    [Fact]
    public void Undo_walks_back_through_earlier_sessions_and_across_lines()
    {
        var lines = FiveSynced();
        var s = new SyncSession(lines, Opt(), 0);
        Assert.Equal(new WordRef(2, 0), s.Begin(0, false).Word);

        // luna: s = 12500 -> 10500. Adiós = 12000 + 1500 = 13500 (la siguiente de la frase, luna, queda sin marcar).
        Assert.Equal(new SyncUndo(new WordRef(1, 1), 10500), s.Undo());
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 13500));

        // Adiós: s = 12000 -> 10000. cruel (otra frase) = 10900 + 1500 = 12400.
        Assert.Equal(new SyncUndo(new WordRef(1, 0), 10000), s.Undo());
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12400));

        // cruel: s = 10900 -> 8900. mundo = 10400 + 1500 = 11900.
        Assert.Equal(new SyncUndo(new WordRef(0, 2), 8900), s.Undo());
        AssertTimes(lines, (10000, 10400), (10400, 11900));

        Assert.Equal(new SyncUndo(new WordRef(0, 1), 8400), s.Undo());
        AssertTimes(lines, (10000, 11500));

        Assert.Equal(new SyncUndo(new WordRef(0, 0), 8000), s.Undo());
        AssertTimes(lines);

        Assert.Null(s.Undo());
        Assert.Null(s.Undo());
        AssertTimes(lines);
        Assert.True(s.IsRunning);
        Assert.Equal(new WordRef(0, 0), s.NextWord);
    }

    [Fact]
    public void Undo_rewind_never_goes_below_zero()
    {
        var lines = Sheet("Hola mundo", (500, 1000));
        var s = new SyncSession(lines, Opt(), 0);
        s.Begin(0, false);
        Assert.Equal(new SyncUndo(new WordRef(0, 0), 0), s.Undo());
        // s = 2000 -> 0; s = 2001 -> 1.
        lines = Sheet("Hola mundo", (2000, 3000));
        s = new SyncSession(lines, Opt(), 0);
        s.Begin(0, false);
        Assert.Equal(0, s.Undo()!.Value.RewindToMs);
        lines = Sheet("Hola mundo", (2001, 3000));
        s = new SyncSession(lines, Opt(), 0);
        s.Begin(0, false);
        Assert.Equal(1, s.Undo()!.Value.RewindToMs);
    }

    [Fact]
    public void Undo_with_nothing_before_k_returns_null_and_changes_nothing()
    {
        var lines = Song(U, U, U, (12000, 13500));
        var before = Snap(lines);
        var s = new SyncSession(lines, Opt(), 0);
        Assert.Equal(SyncStartOutcome.Ready, s.Begin(0, false).Outcome);
        Assert.Null(s.Undo());
        Assert.Equal(before, Snap(lines));
    }

    [Theory]
    [InlineData(19, 0, 1000)]
    [InlineData(20, 0, 980)]
    [InlineData(500, 0, 500)]
    [InlineData(501, 0, 1000)]
    [InlineData(0, 0, 1000)]
    [InlineData(20, 100, 880)]
    [InlineData(600, 100, 900)]
    public void Queue_delay_and_latency_are_compensated_on_tap(int queue, int latency, int expectedStart)
    {
        var lines = Song();
        var s = new SyncSession(lines, Opt(), latency);
        s.Begin(0, false);
        Assert.True(s.Tap(1000, queue).IsAccepted);
        Assert.Equal(expectedStart, lines[0].Words[0].StartMs);
    }

    [Theory]
    [InlineData(5000, 2000)]    // latencia 5000 se lleva a 1000
    [InlineData(-5, 3000)]      // latencia negativa se lleva a 0
    [InlineData(1000, 2000)]
    [InlineData(1001, 2000)]
    public void Session_latency_is_clamped(int latency, int expectedStart)
    {
        var lines = Song();
        var s = new SyncSession(lines, Opt(), latency);
        s.Begin(0, false);
        Assert.True(s.Tap(3000).IsAccepted);
        Assert.Equal(expectedStart, lines[0].Words[0].StartMs);
    }

    [Fact]
    public void Tap_with_a_raw_position_smaller_than_the_compensation_clamps_to_zero()
    {
        var lines = Song();
        var s = new SyncSession(lines, Opt(), 1000);
        s.Begin(0, false);
        Assert.True(s.Tap(10, 500).IsAccepted);
        Assert.Equal(0, lines[0].Words[0].StartMs);
    }

    [Fact]
    public void Tap_past_the_audio_end_is_rejected_and_the_session_keeps_running()
    {
        var lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));
        var s = new SyncSession(lines, Opt(21000), 0);
        s.Begin(0, false);
        Assert.Equal(MarkOutcome.PastAudioEnd, s.Tap(20990).Outcome);
        Assert.True(s.IsRunning);
        Assert.True(s.Tap(20950).IsAccepted);
        Assert.False(s.IsRunning);
    }

    [Theory]
    [InlineData(0, 10850, false)]
    [InlineData(0, 10851, true)]
    [InlineData(150, 11000, false)]    // 11000 - 150 = 10850
    [InlineData(150, 11001, true)]     // 10851
    [InlineData(1000, 11850, false)]
    [InlineData(1000, 11851, true)]
    [InlineData(150, -100, false)]     // se lleva a 0
    public void HasPassedWindow_applies_latency(int latency, int raw, bool expected)
    {
        var lines = Song((10000, 10900), U, (10900, 12000));
        var s = new SyncSession(lines, Opt(), latency);
        s.Begin(30000, false);
        Assert.Equal(expected, s.HasPassedWindow(raw));
    }

    [Fact]
    public void HasPassedWindow_is_false_when_not_running_even_if_passed()
    {
        var lines = Song((10000, 10900), U, (10900, 12000));
        var s = new SyncSession(lines, Opt(), 0);
        Assert.False(s.HasPassedWindow(50000));
        s.Begin(0, false);
        Assert.True(s.HasPassedWindow(50000));
        s.Stop();
        Assert.False(s.HasPassedWindow(50000));
    }

    [Fact]
    public void Session_mutates_the_lines_it_was_given_and_next_word_follows()
    {
        var lines = Song();
        var s = new SyncSession(lines, Opt(), 0);
        s.Begin(0, false);
        Assert.Equal(new WordRef(0, 0), s.NextWord);
        s.Tap(100);
        Assert.Equal(100, lines[0].Words[0].StartMs);
        Assert.Equal(new WordRef(0, 1), s.NextWord);
        s.Stop();
        Assert.Equal(new WordRef(0, 1), s.NextWord);
    }

    [Fact]
    public void Hole_filling_session_keeps_running_after_the_hole_is_filled()
    {
        // k = mundo (hueco). Al rellenarlo todavía quedan palabras sin marcar al final.
        var lines = Song((10000, 10900), U, (10900, 12000));
        var s = new SyncSession(lines, Opt(), 0);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 1), 8000), s.Begin(30000, false));
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10010).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToNext, s.Tap(10890).Outcome);
        Assert.True(s.IsRunning);
        Assert.True(s.Tap(10400).IsAccepted);
        // Adiós, luna, Vuelve y ya siguen sin marcar: la sesión continúa.
        Assert.True(s.IsRunning);
        Assert.Equal(new WordRef(1, 0), s.NextWord);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000));
    }

    [Fact]
    public void Constructor_and_methods_reject_null()
    {
        Assert.Throws<ArgumentNullException>(() => new SyncSession(null!, Opt(), 0));
        Assert.Throws<ArgumentNullException>(() => new SyncSession(Song(), null!, 0));
    }
}
