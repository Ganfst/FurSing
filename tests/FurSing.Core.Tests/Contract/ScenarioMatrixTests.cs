using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Escenarios (a) a (u2), "re-tap" y "bracket" de la matriz, con valores derivados del contrato.</summary>
public class ScenarioMatrixTests
{
    private static readonly (int? S, int? E)[] AfterMundo = [(10000, 10400), (10400, 11900)];

    [Theory]
    [InlineData(10700)]
    [InlineData(13100)]
    [InlineData(0)]
    public void B_resume_after_Esc_mid_phrase_without_user_choice_uses_pre_roll(int cursor)
    {
        // p = mundo@10400: max(0, 10400 - 2000) = 8400 para cualquier cursor.
        var lines = Song(AfterMundo);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), 8400), LyricsTiming.PlanStart(lines, cursor, false, Opt()));
    }

    [Theory]
    [InlineData(10700)]
    [InlineData(13100)]
    [InlineData(0)]
    public void B_resume_with_user_choice_uses_the_cursor_when_usable(int cursor)
    {
        // Sin c, hi = 59950; cursor + 500 <= 59950 siempre: se usa la posición del usuario.
        var lines = Song(AfterMundo);
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 2), cursor), LyricsTiming.PlanStart(lines, cursor, true, Opt()));
    }

    [Fact]
    public void C_stop_after_cruel_then_adios_trims_cruel()
    {
        var lines = Song((10000, 10400), (10400, 10900), (10900, 12400));
        Assert.Equal(8900, LyricsTiming.PlanStart(lines, 11400, false, Opt()).StartMs);
        Assert.Equal(11400, LyricsTiming.PlanStart(lines, 11400, true, Opt()).StartMs);

        // Adiós@12000: cruel (otra frase) = min(12400, 12000) = 12000. Adiós = 13500.
        Assert.True(Mark(lines, 12000).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 13500));
    }

    [Fact]
    public void D_audio_ends_with_ya_unmarked()
    {
        var o = Opt(21000);
        var lines = Song((10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21000));
        // p = Vuelve@20000: 18000. Con elección del usuario y 0 + 500 <= 20950: 0.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(2, 1), 18000), LyricsTiming.PlanStart(lines, 0, false, o));
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(2, 1), 0), LyricsTiming.PlanStart(lines, 0, true, o));
        Assert.Equal(MarkOutcome.PastAudioEnd, Mark(lines, 20990, o).Outcome);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(19, false)]
    [InlineData(20, false)]
    [InlineData(49, false)]
    [InlineData(50, true)]
    public void E_second_mark_is_accepted_from_plus_50(int delta, bool accepted)
    {
        var lines = Song((10000, 11500));
        Assert.Equal(accepted, Mark(lines, 10000 + delta).IsAccepted);
    }

    [Fact]
    public void F_latency_150_first_raw_mark_at_100_clamps_to_zero_and_next_needs_50()
    {
        var lines = Song();
        var s = new SyncSession(lines, Opt(), 150);
        // Sin p ni c y usable: la posición actual 0.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 0), s.Begin(0, false));
        // t = max(0, 100 - 150) = 0, lo = 0: aceptada. Hola = 0 + 1500.
        Assert.True(s.Tap(100).IsAccepted);
        AssertTimes(lines, (0, 1500));
        // Guarda ya desarmada: lo = 50. raw 199 -> t 49 rechazada; raw 200 -> t 50 aceptada.
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(199).Outcome);
        Assert.True(s.Tap(200).IsAccepted);
        AssertTimes(lines, (0, 50), (50, 1550));
    }

    [Fact]
    public void G_narrow_hole_cursor_far_away()
    {
        var lines = Song((10000, 10900), U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
        // k = mundo, p = Hola@10000, c = cruel@10900: hi = 10850. 30000 no es usable: 10000 - 2000.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 1), 8000), LyricsTiming.PlanStart(lines, 30000, false, Opt()));
        Assert.Equal(8000, LyricsTiming.PlanStart(lines, 30000, true, Opt()).StartMs);
        // 10350 + 500 = 10850 <= 10850: usable en el límite; 10351 ya no.
        Assert.Equal(10350, LyricsTiming.PlanStart(lines, 10350, true, Opt()).StartMs);
        Assert.Equal(8000, LyricsTiming.PlanStart(lines, 10351, true, Opt()).StartMs);
    }

    [Fact]
    public void G_wide_hole_new_line_between_two_synced_phrases()
    {
        var lines = Sheet("Hola mundo cruel\nNueva línea\nAdiós luna",
            (10000, 10400), (10400, 10900), (10900, 12400), U, U, (25000, 25500), (25500, 27000));
        // p = cruel@10900, c = Adiós@25000: hi = 24950.
        Assert.Equal(8900, LyricsTiming.PlanStart(lines, 40000, false, Opt()).StartMs);
        Assert.Equal(8900, LyricsTiming.PlanStart(lines, 24000, false, Opt()).StartMs);
        Assert.Equal(8900, LyricsTiming.PlanStart(lines, 40000, true, Opt()).StartMs);
        // 24000 + 500 = 24500 <= 24950: usable por elección del usuario.
        Assert.Equal(24000, LyricsTiming.PlanStart(lines, 24000, true, Opt()).StartMs);
    }

    [Fact]
    public void G2_hole_at_the_head()
    {
        var lines = Sheet("Intro nueva\nHola mundo", U, U, (10000, 10400), (10400, 11900));
        // Sin p, c = Hola@10000: hi = 9950.
        Assert.Equal(new SyncStartPlan(SyncStartOutcome.Ready, new WordRef(0, 0), 0), LyricsTiming.PlanStart(lines, 30000, false, Opt()));
        Assert.Equal(0, LyricsTiming.PlanStart(lines, 30000, true, Opt()).StartMs);
        Assert.Equal(5000, LyricsTiming.PlanStart(lines, 5000, true, Opt()).StartMs);
        // 9450 + 500 = 9950 usable; 9451 no.
        Assert.Equal(9450, LyricsTiming.PlanStart(lines, 9450, true, Opt()).StartMs);
        Assert.Equal(0, LyricsTiming.PlanStart(lines, 9451, true, Opt()).StartMs);
        // Rellenar la cabeza: Mark(0) vale, Mark(9950) vale, Mark(9951) pasa el límite.
        Assert.True(Mark(Clone(lines), 0).IsAccepted);
        Assert.True(Mark(Clone(lines), 9950).IsAccepted);
        Assert.Equal(MarkOutcome.TooCloseToNext, Mark(Clone(lines), 9951).Outcome);
    }

    [Fact]
    public void H_fill_the_narrow_hole()
    {
        var o = Opt();
        (int? S, int? E)[] state = [(10000, 10900), U, (10900, 12000)];
        var lines = Song(state);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, Mark(lines, 10010, o).Outcome);
        Assert.Equal(MarkOutcome.TooCloseToNext, Mark(lines, 10890, o).Outcome);
        AssertTimes(lines, state);
        Assert.True(Mark(lines, 10400, o).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000));
    }

    [Fact]
    public void H2_two_word_hole_first_mark_is_clipped_by_the_next_synced_start()
    {
        var o = Opt();
        // Hola 10000-10900, h1 h2 sin marcar, cruel@10900.
        var lines = Sheet("Hola h1 h2 cruel", (10000, 10900), U, U, (10900, 12400));
        Assert.True(Mark(lines, 10300, o).IsAccepted);
        // h1 = min(10300 + 1500, cruel@10900) = 10900; Hola termina en 10300.
        AssertTimes(lines, (10000, 10300), (10300, 10900), U, (10900, 12400));
        Assert.True(Mark(lines, 10500, o).IsAccepted);
        // h2: la siguiente de la frase está sincronizada: termina en 10900. h1 termina en 10500.
        AssertTimes(lines, (10000, 10300), (10300, 10500), (10500, 10900), (10900, 12400));
    }

    [Fact]
    public void I_to_L_merge_scenarios_are_covered_by_the_worked_examples_but_keep_cheap_cross_checks()
    {
        // (k) Borrar la primera estrofa (L0 y L1): se pierden 5 y se conserva Vuelve ya.
        // Prefijo vacío, sufijo ya vuelve. Vuelve conserva su fin (su sucesora es pareja); ya es la última de ambas.
        const string text = "Vuelve ya";
        var r = Merge(Song(E1Final), text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines, (20000, 20600), (20600, 22100));
        Assert.Equal(2, r.PreservedSyncedWords);
        Assert.Equal(5, r.LostSyncedWords);
    }

    [Fact]
    public void M_last_word_near_the_audio_end()
    {
        var o = Opt();
        (int? S, int? E)[] prefix = [(10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 21500)];

        // hiEnd = 59950: 59900 vale. ya = min(59900 + 1500, 60000) = 60000. Vuelve termina en 59900.
        var lines = Song(prefix);
        Assert.True(Mark(lines, 59900, o).IsAccepted);
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 59900), (59900, 60000));

        // 59985 > 59950: pasada del final.
        lines = Song(prefix);
        Assert.Equal(MarkOutcome.PastAudioEnd, Mark(lines, 59985, o).Outcome);
        AssertTimes(lines, prefix);
    }

    [Fact]
    public void N_cap_5000_is_trimmed_by_the_next_phrase_start()
    {
        var o = Opt(60000, 5000);
        var lines = Song();
        foreach (var t in new[] { 10000, 10400, 10900 })
            Assert.True(Mark(lines, t, o).IsAccepted);
        // cruel = 10900 + 5000 = 15900.
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 15900));
        Assert.True(Mark(lines, 12000, o).IsAccepted);
        // cruel = min(15900, 12000) = 12000.
        AssertTimes(lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 17000));
    }

    [Fact]
    public void O2_joining_two_words_loses_the_two_and_keeps_the_rest()
    {
        // Medio 2x1 sin anclas ni sustituciones. L0: w=2, x=1 (cruel): 2 >= 2 confiable; 'holamundo' sin pareja.
        const string text = "Holamundo cruel\nAdiós luna\n\nVuelve ya";
        var r = Merge(Song(E1Final), text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines, U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
        Assert.Equal(5, r.PreservedSyncedWords);
        Assert.Equal(2, r.LostSyncedWords);
    }

    [Fact]
    public void P_typo_in_first_line_plus_new_line_before_L2_loses_nothing()
    {
        // Prefijo hola; sufijo ya vuelve; medio 4x6 con anclas cruel adios luna (diagonales) y sustitución mundo/mnudo.
        // luna: sucesora 'nueva' no es pareja de Vuelve: min(12500 + 1500, Vuelve@20000) = 14000.
        const string text = "Hola mnudo cruel\nAdiós luna\nNueva linea\n\nVuelve ya";
        var r = Merge(Song(E1Final), text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), U, U, (20000, 20600), (20600, 22100));
        Assert.Equal(7, r.PreservedSyncedWords);
        Assert.Equal(0, r.LostSyncedWords);
    }

    [Fact]
    public void Bracket_delete_line_B_fix_typo_in_C_insert_X()
    {
        var current = Sheet("Hola mundo cruel\nAdiós luna\nVuelbe ya\nFin del tema",
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000),
            (20000, 20600), (20600, 22100), (30000, 30500), (30500, 31000), (31000, 32500));
        // Prefijo hola mundo cruel; sufijo tema del fin. Medio 4x4: único par igual ya-ya (old3,new1).
        // Antes del ancla: 3 viejas contra 1 nueva (no hay sustitución); después: 0 viejas contra 2 nuevas.
        // 'Vuelve ya': w=2, x=1, 2 >= 2 confiable: ya conserva 20600 (no Vuelve). 'Otra vez': no confiable.
        // cruel: sucesora Vuelve sin pareja: min(10900 + 1500, ya@20600) = 12400.
        // ya: sucesora 'otra' no es pareja de Fin: min(20600 + 1500, Fin@30000) = 22100.
        const string text = "Hola mundo cruel\nVuelve ya\nOtra vez\nFin del tema";
        var r = Merge(current, text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines, (10000, 10400), (10400, 10900), (10900, 12400), U, (20600, 22100), U, U, (30000, 30500), (30500, 31000), (31000, 32500));
        Assert.Equal(7, r.PreservedSyncedWords);
        Assert.Equal(3, r.LostSyncedWords);
    }

    [Fact]
    public void U_paste_unrelated_lyrics_two_lines_replaced_by_three_clears_everything()
    {
        // Anclas posibles: quiero y ti (2 pares). Ninguna línea nueva llega a x >= w/2 y ninguna es una línea vieja completa.
        var current = Sheet("Te quiero a ti\ny nada más", (1000, 1500), (1500, 2000), (2000, 2300), (2300, 4000), (4000, 4400), (4400, 4800), (4800, 6300));
        const string text = "Hoy no puedo\ny no quiero\nhablar de ti";
        var r = Merge(current, text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines);
        Assert.Equal(0, r.PreservedSyncedWords);
        Assert.Equal(7, r.LostSyncedWords);
    }

    [Fact]
    public void U2_paste_unrelated_lyrics_with_the_same_number_of_lines_clears_everything()
    {
        var current = Sheet("Te quiero a ti\ny nada más", (1000, 1500), (1500, 2000), (2000, 2300), (2300, 4000), (4000, 4400), (4400, 4800), (4800, 6300));
        const string text = "Hoy no puedo\ny no quiero hablar de ti";
        var r = Merge(current, text);
        AssertStructure(r.Lines, text);
        AssertTimes(r.Lines);
        Assert.Equal(7, r.LostSyncedWords);
    }

    [Fact]
    public void Retap_replayed_word_is_rejected_by_the_resume_guard()
    {
        // Se reproduce 'mundo' (10400) y el usuario pulsa a 10460, 60 ms tarde: g = 10550, se rechaza.
        var lines = Song(AfterMundo);
        var s = new SyncSession(lines, Opt(), 0);
        s.Begin(10700, false);
        Assert.Equal(MarkOutcome.TooCloseToPrevious, s.Tap(10460).Outcome);
        AssertTimes(lines, AfterMundo);
        Assert.Equal(new WordRef(0, 2), s.NextWord);
        Assert.True(s.IsRunning);
    }
}
