using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Ejemplos resueltos E1 a E10 del contrato (sección 8), comprobando todas las palabras de la hoja.</summary>
public class WorkedExampleTimingTests
{
    [Fact]
    public void E1_full_pass_with_intermediate_states()
    {
        var lines = Song();
        var o = Opt();

        // Hola@10000: siguiente palabra de la misma frase sin sincronizar, fin = 10000 + 1500 = 11500.
        var r = Mark(lines, 10000, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 0), null), r);
        AssertTimes(lines, (10000, 11500));

        // mundo@10400: Hola termina en 10400 (misma frase); mundo = 10400 + 1500 = 11900.
        r = Mark(lines, 10400, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 1), new WordRef(0, 0)), r);
        AssertTimes(lines, (10000, 10400), (10400, 11900));

        // cruel@10900: mundo termina en 10900; cruel (final de frase) = 10900 + 1500 = 12400.
        r = Mark(lines, 10900, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 2), new WordRef(0, 1)), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12400));

        // Adiós@12000: cruel (otra frase) = min(12400, 12000) = 12000; Adiós = 12000 + 1500 = 13500.
        r = Mark(lines, 12000, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(1, 0), new WordRef(0, 2)), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 13500));

        // luna@12500: Adiós termina en 12500; luna = 12500 + 1500 = 14000.
        r = Mark(lines, 12500, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(1, 1), new WordRef(1, 0)), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000));

        // Vuelve@20000: luna (otra frase) = min(14000, 20000) = 14000, no se alarga; Vuelve = 21500.
        r = Mark(lines, 20000, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(2, 0), new WordRef(1, 1)), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21500));

        // ya@20600: Vuelve termina en 20600; ya = 20600 + 1500 = 22100.
        r = Mark(lines, 20600, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(2, 1), new WordRef(2, 0)), r);
        AssertTimes(lines, E1Final);
        Assert.Null(LyricsTiming.FindNextToMark(lines));
        Assert.Equal(MarkOutcome.NothingToMark, Mark(lines, 30000, o).Outcome);
    }

    [Fact]
    public void E2_minimum_gap_49_rejected_50_accepted()
    {
        var o = Opt();
        // Hola@10000 (fin 11500). Límite inferior = 10050.
        var lines = Song((10000, 11500));
        var r = Mark(lines, 10049, o);
        Assert.Equal(new MarkResult(MarkOutcome.TooCloseToPrevious, new WordRef(0, 1), null), r);
        AssertTimes(lines, (10000, 11500));

        lines = Song((10000, 11500));
        r = Mark(lines, 10050, o);
        Assert.True(r.IsAccepted);
        // Hola termina en 10050; mundo = 10050 + 1500 = 11550.
        AssertTimes(lines, (10000, 10050), (10050, 11550));
    }

    [Fact]
    public void E3_audio_end_rejects_20990_and_accepts_20950()
    {
        var o = Opt(21000);
        var lines = Song();
        foreach (var t in new[] { 10000, 10400, 10900, 12000, 12500, 20000 })
            Assert.True(Mark(lines, t, o).IsAccepted);

        // Vuelve = min(20000 + 1500, 21000) = 21000. Todas las demás como en E1.
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));

        // hiEnd = 21000 - 50 = 20950, así que 20990 está pasado.
        var r = Mark(lines, 20990, o);
        Assert.Equal(new MarkResult(MarkOutcome.PastAudioEnd, new WordRef(2, 1), null), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));

        // 20950: ya = min(20950 + 1500, 21000) = 21000 (21000 >= 21000); Vuelve termina en 20950.
        r = Mark(lines, 20950, o);
        Assert.True(r.IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20950), (20950, 21000));
    }

    private static List<LyricLine> E4State() => Song(
        (10000, 10900), U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));

    [Fact]
    public void E4_hole_rejections_and_fill()
    {
        var o = Opt();
        // lo = 10000 + 50 = 10050; hiNext = 10900 - 50 = 10850.
        var lines = E4State();
        var before = Snap(lines);
        var r = Mark(lines, 10010, o);
        Assert.Equal(new MarkResult(MarkOutcome.TooCloseToPrevious, new WordRef(0, 1), null), r);
        Assert.Equal(before, Snap(lines));

        r = Mark(lines, 10890, o);
        Assert.Equal(new MarkResult(MarkOutcome.TooCloseToNext, new WordRef(0, 1), null), r);
        Assert.Equal(before, Snap(lines));

        r = Mark(lines, 10400, o);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 1), new WordRef(0, 0)), r);
        // mundo: la siguiente de la frase (cruel) está sincronizada, así que termina en 10900. Hola termina en 10400.
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
        Assert.Null(LyricsTiming.FindNextToMark(lines));
    }

    private static List<LyricLine> E5State() => Song((10000, 10400), (10400, 11900));

    [Fact]
    public void E5_resume_guard_three_calls_on_the_same_starting_state()
    {
        var o = Opt();
        // Guarda g = 10400 + 150 = 10550 (no hay siguiente sincronizada y hiEnd = 59950).
        var lines = E5State();
        var before = Snap(lines);
        var r = Mark(lines, 10460, o, true);
        Assert.Equal(new MarkResult(MarkOutcome.TooCloseToPrevious, new WordRef(0, 2), null), r);
        Assert.Equal(before, Snap(lines));

        // Sin guarda lo = 10450, 10460 vale: cruel@10460; mundo termina en 10460; cruel = 10460 + 1500 = 11960.
        lines = E5State();
        r = Mark(lines, 10460, o);
        Assert.True(r.IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10460), (10460, 11960));

        // Con guarda, 10550 vale: mundo termina en 10550; cruel = 12050.
        lines = E5State();
        r = Mark(lines, 10550, o, true);
        Assert.True(r.IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10550), (10550, 12050));

    }

    [Fact]
    public void E6_no_room_for_mark_and_plan_start()
    {
        var o = Opt();
        // lo = 1050, hiNext = 1060 - 50 = 1010 < lo.
        var lines = Sheet("A B C", (1000, 1060), U, (1060, 2560));
        var before = Snap(lines);
        var r = Mark(lines, 5000, o);
        Assert.Equal(new MarkResult(MarkOutcome.NoRoom, new WordRef(0, 1), null), r);
        Assert.Equal(before, Snap(lines));
        Assert.Equal(MarkOutcome.NoRoom, Mark(lines, 1030, o).Outcome);

        var plan = LyricsTiming.PlanStart(lines, 3000, true, o);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.NoRoom, new WordRef(0, 1), 0), plan);
    }

    [Fact]
    public void E7_plan_start_cases_a_to_g()
    {
        var o = Opt();

        // (a) Nada sincronizado: sin p ni c y usable (15500 <= 59950): la posición actual.
        var lines = Song();
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 15000), LyricsTiming.PlanStart(lines, 15000, false, o));

        // (b) p = mundo@10400: max(0, 10400 - 2000) = 8400.
        lines = Song((10000, 10400), (10400, 11900));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), LyricsTiming.PlanStart(lines, 10700, false, o));

        // (c) Elección del usuario: 30000 + 500 <= 59950, usable.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 30000), LyricsTiming.PlanStart(lines, 30000, true, o));

        // (d) 59800 + 500 = 60300 > 59950: no usable, se vuelve al pre-roll del predecesor.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), LyricsTiming.PlanStart(lines, 59800, true, o));

        // (e) k = Hola, sin p, c = Adiós@12000: hi = 11950. 30000 no es usable, con cualquier indicador: 0.
        lines = Song(U, U, U, (12000, 13500));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 0), LyricsTiming.PlanStart(lines, 30000, false, o));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 0), LyricsTiming.PlanStart(lines, 30000, true, o));

        // (f) 5000 + 500 <= 11950, usable por elección del usuario.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 5000), LyricsTiming.PlanStart(lines, 5000, true, o));

        // (g) Duración 21000, todo sincronizado salvo ya (Vuelve@20000): p.Start - 2000 = 18000.
        lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(2, 1), 18000), LyricsTiming.PlanStart(lines, 0, false, Opt(21000)));
    }

    [Fact]
    public void E8_clear_from_returns_count_and_restores_previous_end()
    {
        var o = Opt();
        // Vuelve y ya sincronizadas: 2. luna = min(12500 + 1500, nada después) = 14000.
        var lines = Song(E1Final);
        Assert.Equal(2, LyricsTiming.ClearFrom(lines, new WordRef(2, 0), o));
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000));

        // luna estaba recortada a 13000 por un Vuelve@13000 erróneo; al borrar vuelve a 14000.
        lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (13000, 20600), (20600, 22100));
        Assert.Equal(2, LyricsTiming.ClearFrom(lines, new WordRef(2, 0), o));
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000));
    }

    [Fact]
    public void E9_clear_word_re_derives_previous_end()
    {
        var lines = Song(E1Final);
        Assert.True(LyricsTiming.ClearWord(lines, new WordRef(0, 1), Opt()));
        // Hola: siguiente sin sincronizar, 10000 + 1500 = 11500, recortado a la primera sincronizada posterior (cruel@10900).
        AssertTimes(lines, (10000, 10900), U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void E10_sync_session_walkthrough()
    {
        var lines = Song((10000, 10400), (10400, 11900));
        var s = new SyncSession(lines, Opt(), 0);
        Assert.False(s.IsRunning);
        Assert.Equal(new WordRef(0, 2), s.NextWord);

        var plan = s.Begin(10700, false);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), plan);
        Assert.True(s.IsRunning);

        // Guarda armada: g = 10400 + 150 = 10550.
        var r = s.Tap(10460);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, r.Outcome);
        AssertTimes(lines, (10000, 10400), (10400, 11900));

        r = s.Tap(10900);
        Assert.Equal(new MarkResult(MarkOutcome.Accepted, new WordRef(0, 2), new WordRef(0, 1)), r);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12400));

        // Deshacer cruel: s = 10900, rebobina a 8900; mundo = min(10400 + 1500, nada) = 11900.
        Assert.Equal(new SyncUndo(new WordRef(0, 2), 8900), s.Undo());
        AssertTimes(lines, (10000, 10400), (10400, 11900));
        // La guarda se rearma: 10460 vuelve a rechazarse.
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10460).Outcome);

        // Deshacer mundo: s = 10400, rebobina a 8400; Hola = 10000 + 1500 = 11500.
        Assert.Equal(new SyncUndo(new WordRef(0, 1), 8400), s.Undo());
        AssertTimes(lines, (10000, 11500));

        // Deshacer Hola: s = 10000, rebobina a 8000.
        Assert.Equal(new SyncUndo(new WordRef(0, 0), 8000), s.Undo());
        AssertTimes(lines);

        // Ya no hay palabra anterior a k.
        Assert.Null(s.Undo());
        AssertTimes(lines);
    }

    [Fact]
    public void E10_latency_150_compensates_the_tap()
    {
        var lines = Song((10000, 10400), (10400, 11900));
        var s = new SyncSession(lines, Opt(), 150);
        Assert.Equal(SyncStartOutcome.Ready, s.Begin(10700, false).Outcome);
        // 11050 - 150 = 10900.
        var r = s.Tap(11050);
        Assert.True(r.IsAccepted);
        Assert.Equal(10900, lines[0].Words[2].StartMs);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12400));
    }

    [Fact]
    public void E10_marking_the_last_unsynced_word_stops_the_session()
    {
        var lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21500));
        var s = new SyncSession(lines, Opt(), 0);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(2, 1), 18000), s.Begin(0, false));
        Assert.True(s.IsRunning);
        // Guarda g = 20000 + 150 = 20150; 21000 la respeta. ya = 21000 + 1500 = 22500.
        Assert.True(s.Tap(21000).IsAccepted);
        Assert.False(s.IsRunning);
        Assert.Null(s.NextWord);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000), (21000, 22500));
        Assert.Throws<InvalidOperationException>(() => s.Tap(30000));
        Assert.Throws<InvalidOperationException>(() => s.Undo());
    }
}
