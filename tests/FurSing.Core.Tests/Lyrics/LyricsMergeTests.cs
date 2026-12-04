using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Tests.Timing;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Lyrics;

/// <summary>M1 a M7: fusión de una letra editada con los tiempos de la actual.</summary>
public sealed class LyricsMergeTests
{
    private static LyricsMergeResult Merge(List<LyricLine> current, string editedText, int maxCells = LyricsMerge.DefaultMaxAlignmentCells)
        => LyricsMerge.Merge(current, LyricsParser.Parse(editedText), Options(), maxCells);

    private static List<LyricLine> Sync(string text, params int[] marks)
    {
        var lines = LyricsParser.Parse(text);
        MarkAll(lines, Options(), marks);
        return lines;
    }

    private static List<(string Text, int? Start, int? End)> Times(IReadOnlyList<LyricLine> lines)
        => lines.SelectMany(l => l.Words).Select(w => (w.Text, w.StartMs, w.EndMs)).ToList();

    private static void AssertSameTimes(IReadOnlyList<LyricLine> expected, int expectedLine, int expectedWord, IReadOnlyList<LyricLine> actual, int line, int word)
    {
        var e = expected[expectedLine].Words[expectedWord];
        AssertWord(actual, line, word, e.StartMs, e.EndMs);
    }

    // ---- M1 ----

    [Fact]
    public void M1_key_ignores_accents_case_and_punctuation()
    {
        var key = LyricsMerge.GetWordKey("Adiós");

        Assert.Equal("adios", key);
        Assert.Equal(key, LyricsMerge.GetWordKey("adios"));
        Assert.Equal(key, LyricsMerge.GetWordKey("¡ADIÓS!"));
        Assert.Equal("nandu", LyricsMerge.GetWordKey("Ñandú,"));
        Assert.Equal("abc123", LyricsMerge.GetWordKey("(abc-123)"));
    }

    [Fact]
    public void M1_key_of_a_word_without_letters_or_digits_is_the_text_itself()
    {
        Assert.Equal("♪", LyricsMerge.GetWordKey("♪"));
        Assert.Equal("- ...", LyricsMerge.GetWordKey("- ..."));
        Assert.Equal("", LyricsMerge.GetWordKey(""));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.GetWordKey(null!));
    }

    [Fact]
    public void Default_alignment_limit_is_four_million_cells()
    {
        Assert.Equal(4_000_000, LyricsMerge.DefaultMaxAlignmentCells);
    }

    [Fact]
    public void Merge_throws_for_null_arguments()
    {
        var lines = Song();

        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(null!, lines, Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(lines, null!, Options()));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(lines, lines, null!));
    }

    // ---- Ejemplos X1 a X12 ----

    [Fact]
    public void X1_a_typo_in_a_word_keeps_every_timing()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mnudo cruel\nAdiós luna\n\nVuelve ya");

        Assert.Equal(0, result.LostSyncedWords);
        Assert.Equal(7, result.PreservedSyncedWords);
        Assert.False(result.IsUnchanged);
        Assert.Equal("mnudo", result.Lines[0].Words[1].Text);
        Assert.Equal(Snapshot(current).Replace("mundo", "mnudo"), Snapshot(result.Lines));
    }

    [Fact]
    public void X2_an_inserted_line_is_unsynced_and_the_rest_is_kept()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mundo cruel\nNueva línea\nAdiós luna\n\nVuelve ya");

        Assert.Equal(0, result.LostSyncedWords);
        Assert.Equal(7, result.PreservedSyncedWords);
        AssertUnsynced(result.Lines, 1, 0);
        AssertUnsynced(result.Lines, 1, 1);
        AssertWord(result.Lines, 0, 2, 10900, 12000);
        AssertSameTimes(current, 1, 0, result.Lines, 2, 0);
        AssertSameTimes(current, 1, 1, result.Lines, 2, 1);
        AssertSameTimes(current, 2, 1, result.Lines, 3, 1);
        AssertNormalForm(result.Lines);
    }

    [Fact]
    public void X3_a_deleted_last_line_loses_its_words_and_re_derives_the_previous_end()
    {
        var result = Merge(SongE1Final(), "Hola mundo cruel\nAdiós luna");

        Assert.Equal(2, result.LostSyncedWords);
        Assert.Equal(5, result.PreservedSyncedWords);
        AssertWord(result.Lines, 1, 1, 12500, 14000);
        AssertWord(result.Lines, 0, 2, 10900, 12000);
    }

    [Fact]
    public void X3_re_derived_end_is_clipped_to_the_duration_of_the_options()
    {
        var current = SongE1Final();

        var result = LyricsMerge.Merge(current, LyricsParser.Parse("Hola mundo cruel\nAdiós luna"), Options(durationMs: 13000));

        AssertWord(result.Lines, 1, 1, 12500, 13000);
    }

    [Fact]
    public void X4_a_split_word_loses_that_word_and_re_derives_the_previous_end()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mun do cruel\nAdiós luna\n\nVuelve ya");

        Assert.Equal(1, result.LostSyncedWords);
        AssertWord(result.Lines, 0, 0, 10000, 10900);
        AssertUnsynced(result.Lines, 0, 1);
        AssertUnsynced(result.Lines, 0, 2);
        AssertSameTimes(current, 0, 2, result.Lines, 0, 3);
        AssertSameTimes(current, 1, 0, result.Lines, 1, 0);
        AssertSameTimes(current, 2, 1, result.Lines, 2, 1);
        AssertNormalForm(result.Lines);
    }

    [Fact]
    public void X5_swapped_lines_keep_the_trusted_line_and_lose_the_other()
    {
        var current = SongE1Final();

        var result = Merge(current, "Adiós luna\nHola mundo cruel\n\nVuelve ya");

        Assert.Equal(2, result.LostSyncedWords);
        AssertUnsynced(result.Lines, 0, 0);
        AssertUnsynced(result.Lines, 0, 1);
        Assert.Equal(10000, result.Lines[1].Words[0].StartMs);
        Assert.Equal(10400, result.Lines[1].Words[1].StartMs);
        AssertWord(result.Lines, 1, 2, 10900, 12400);
        AssertSameTimes(current, 2, 0, result.Lines, 2, 0);
        AssertNormalForm(result.Lines);
    }

    [Fact]
    public void X6_joining_two_lines_keeps_every_timing_and_every_end()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mundo cruel Adiós luna\n\nVuelve ya");

        Assert.Equal(0, result.LostSyncedWords);
        Assert.Equal(7, result.PreservedSyncedWords);
        Assert.False(result.IsUnchanged);
        AssertWord(result.Lines, 0, 2, 10900, 12000);
        AssertWord(result.Lines, 0, 4, 12500, 14000);
        Assert.Equal(Times(current), Times(result.Lines));
    }

    [Fact]
    public void X7_a_word_removed_at_the_start_and_added_at_the_end()
    {
        var current = Sync("I love you", 1000, 1400, 1800);
        AssertWord(current, 0, 0, 1000, 1400);
        AssertWord(current, 0, 2, 1800, 3300);

        var result = Merge(current, "love you so");

        Assert.Equal(1, result.LostSyncedWords);
        Assert.Equal(2, result.PreservedSyncedWords);
        AssertWord(result.Lines, 0, 0, 1400, 1800);
        AssertWord(result.Lines, 0, 1, 1800, 3300);
        AssertUnsynced(result.Lines, 0, 2);
    }

    [Fact]
    public void X8_case_and_punctuation_changes_are_not_losses()
    {
        var current = Sync("oh oh oh", 1000, 2000, 3000);

        var result = Merge(current, "Oh oh oh!");

        Assert.Equal(0, result.LostSyncedWords);
        AssertWord(result.Lines, 0, 0, 1000, 2000);
        AssertWord(result.Lines, 0, 1, 2000, 3000);
        AssertWord(result.Lines, 0, 2, 3000, 4500);
        Assert.False(result.IsUnchanged);
    }

    [Fact]
    public void X9_a_replaced_line_that_is_not_a_near_miss_loses_its_timings()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mundo cruel\nOtra vez\n\nVuelve ya");

        Assert.Equal(2, result.LostSyncedWords);
        AssertUnsynced(result.Lines, 1, 0);
        AssertUnsynced(result.Lines, 1, 1);
        AssertWord(result.Lines, 0, 2, 10900, 12400);
        AssertSameTimes(current, 2, 0, result.Lines, 2, 0);
    }

    [Fact]
    public void X10_a_typo_fixed_in_a_one_word_line_keeps_its_timing()
    {
        var current = Sync("Hola mundo\nVuelbe\nAdiós luna", 1000, 1500, 2000, 3000, 3500);

        var result = Merge(current, "Hola mundo\nVuelve\nAdiós luna");

        Assert.Equal(0, result.LostSyncedWords);
        Assert.Equal(5, result.PreservedSyncedWords);
        Assert.Equal(Snapshot(current).Replace("Vuelbe", "Vuelve"), Snapshot(result.Lines));
    }

    [Fact]
    public void X11_unrelated_text_loses_every_timing()
    {
        var current = SongE1Final();

        var result = Merge(current, "alfa beta gamma delta\nepsilon\n\nzeta eta theta iota kappa");

        Assert.Equal(7, result.LostSyncedWords);
        Assert.Equal(0, result.PreservedSyncedWords);
        Assert.Equal(new TimingStats(10, 0), LyricsTiming.Count(result.Lines));
        Assert.All(result.Lines.SelectMany(l => l.Words), w => Assert.Equal((null, null), (w.StartMs, w.EndMs)));
    }

    [Fact]
    public void X12_same_text_with_different_white_space_is_unchanged()
    {
        var current = SongE1Final();

        var spaced = Merge(current, "Hola   mundo\tcruel \r\nAdiós  luna\r\n\r\n\r\n  Vuelve ya\r\n");
        var identical = Merge(current, LyricsParser.ToText(current));

        Assert.True(spaced.IsUnchanged);
        Assert.True(identical.IsUnchanged);
        Assert.Equal(0, spaced.LostSyncedWords);
        Assert.Equal(0, identical.LostSyncedWords);
        Assert.Equal(Snapshot(current), Snapshot(spaced.Lines));
    }

    // ---- M7 ----

    [Fact]
    public void M7_a_change_of_stanza_flag_is_not_unchanged_but_loses_nothing()
    {
        var result = Merge(SongE1Final(), "Hola mundo cruel\n\nAdiós luna\n\nVuelve ya");

        Assert.False(result.IsUnchanged);
        Assert.Equal(0, result.LostSyncedWords);
        Assert.True(result.Lines[1].StartsStanza);
    }

    [Fact]
    public void M7_a_change_of_case_is_not_unchanged()
    {
        var result = Merge(SongE1Final(), "hola mundo cruel\nAdiós luna\n\nVuelve ya");

        Assert.False(result.IsUnchanged);
        Assert.Equal(0, result.LostSyncedWords);
    }

    [Fact]
    public void M7_words_that_were_unsynced_in_current_are_carried_but_not_counted()
    {
        var current = SongE1Final();
        LyricsTiming.ClearFrom(current, new WordRef(2, 0), Options());

        var result = Merge(current, LyricsParser.ToText(current));

        Assert.Equal(5, result.PreservedSyncedWords);
        Assert.Equal(0, result.LostSyncedWords);
        Assert.True(result.IsUnchanged);
        AssertUnsynced(result.Lines, 2, 0);
    }

    [Fact]
    public void M7_current_without_timings_gives_an_unsynced_result()
    {
        var result = Merge(Song(), "Hola mundo cruel\nAdiós luna");

        Assert.Equal(0, result.PreservedSyncedWords);
        Assert.Equal(0, result.LostSyncedWords);
        Assert.Equal(new TimingStats(5, 0), LyricsTiming.Count(result.Lines));
    }

    [Fact]
    public void Merge_handles_empty_sheets()
    {
        var current = SongE1Final();

        var toEmpty = LyricsMerge.Merge(current, [], Options());
        var fromEmpty = LyricsMerge.Merge([], LyricsParser.Parse("a b"), Options());
        var bothEmpty = LyricsMerge.Merge([], [], Options());

        Assert.Empty(toEmpty.Lines);
        Assert.Equal(7, toEmpty.LostSyncedWords);
        Assert.False(toEmpty.IsUnchanged);
        Assert.Equal(new TimingStats(2, 0), LyricsTiming.Count(fromEmpty.Lines));
        Assert.True(bothEmpty.IsUnchanged);
    }

    [Fact]
    public void Merge_does_not_modify_its_inputs_and_returns_new_objects()
    {
        var current = SongE1Final();
        var edited = LyricsParser.Parse("Hola mnudo cruel\nAdiós luna\n\nVuelve ya");
        var currentBefore = Snapshot(current);
        var editedBefore = Snapshot(edited);

        var result = LyricsMerge.Merge(current, edited, Options());

        Assert.Equal(currentBefore, Snapshot(current));
        Assert.Equal(editedBefore, Snapshot(edited));
        Assert.All(result.Lines, line => Assert.DoesNotContain(line, edited));
        Assert.All(result.Lines, line => Assert.DoesNotContain(line, current));
        var resultWords = result.Lines.SelectMany(l => l.Words).ToList();
        Assert.All(resultWords, w => Assert.DoesNotContain(w, edited.SelectMany(l => l.Words)));
        Assert.All(resultWords, w => Assert.DoesNotContain(w, current.SelectMany(l => l.Words)));
    }

    // ---- M3 ----

    [Fact]
    public void M3_prefix_pairs_repeated_words_by_position()
    {
        var current = Sync("oh oh oh", 1000, 2000, 3000);

        var result = Merge(current, "oh oh");

        Assert.Equal(1, result.LostSyncedWords);
        AssertWord(result.Lines, 0, 0, 1000, 2000);
        AssertWord(result.Lines, 0, 1, 2000, 3500);   // ya no es la última de la antigua: se deriva
    }

    [Fact]
    public void M3_the_last_word_in_both_sheets_keeps_its_end()
    {
        var current = Sync("uno dos tres", 1000, 2000, 3000);
        current[0].Words[2].EndMs = 3777;

        var result = Merge(current, "uno dos tres");

        AssertWord(result.Lines, 0, 2, 3000, 3777);
    }

    [Fact]
    public void M3_suffix_anchors_pair_the_end_of_both_sheets()
    {
        var current = Sync("uno dos tres", 1000, 2000, 3000);

        var result = Merge(current, "cero uno dos tres");

        AssertUnsynced(result.Lines, 0, 0);
        AssertWord(result.Lines, 0, 1, 1000, 2000);
        AssertWord(result.Lines, 0, 3, 3000, 4500);
        Assert.Equal(0, result.LostSyncedWords);
    }

    [Fact]
    public void M3_middle_alignment_maximises_equal_pairs()
    {
        var current = Sync("a1 b2 c3 d4 e5 f6", 1000, 2000, 3000, 4000, 5000, 6000);

        // Se quita "c3" y se mueve "b2" detrás de "d4": el alineamiento conserva el mayor número de palabras iguales.
        var result = Merge(current, "a1 d4 b2 e5 f6");

        // Empate entre emparejar "b2" o "d4": el recorrido prefiere saltar palabras antiguas, así que gana "d4".
        Assert.Equal(1000, result.Lines[0].Words[0].StartMs);
        Assert.Equal(4000, result.Lines[0].Words[1].StartMs);
        AssertUnsynced(result.Lines, 0, 2);
        Assert.Equal(5000, result.Lines[0].Words[3].StartMs);
        Assert.Equal(6000, result.Lines[0].Words[4].StartMs);
        Assert.Equal(4, result.PreservedSyncedWords);
        Assert.Equal(2, result.LostSyncedWords);
    }

    [Fact]
    public void M3_alignment_limit_boundary_is_a_plus_one_times_b_plus_one()
    {
        var current = SongE1Final();
        const string swapped = "Adiós luna\nHola mundo cruel\n\nVuelve ya";

        // Tramo central de 5 x 5 palabras: (5 + 1) * (5 + 1) = 36 celdas.
        var aligned = Merge(current, swapped, maxCells: 36);
        var skipped = Merge(current, swapped, maxCells: 35);

        Assert.Equal(2, aligned.LostSyncedWords);
        Assert.Equal(5, skipped.LostSyncedWords);          // solo sobreviven el prefijo/sufijo comunes ("Vuelve ya")
        Assert.Equal(2, skipped.PreservedSyncedWords);
    }

    [Fact]
    public void M4_a_skipped_middle_contributes_no_substitutions_either()
    {
        var current = Sync("Hola mundo\nVuelbe\nAdiós luna", 1000, 1500, 2000, 3000, 3500);
        const string fixedTypo = "Hola mundo\nVuelve\nAdiós luna";

        Assert.Equal(0, Merge(current, fixedTypo, maxCells: 4).LostSyncedWords);   // (1 + 1) * (1 + 1) = 4
        Assert.Equal(1, Merge(current, fixedTypo, maxCells: 3).LostSyncedWords);
    }

    [Fact]
    public void M4_unequal_gaps_do_not_pair_by_position()
    {
        var current = Sync("aaaa bbbb cccc", 1000, 2000, 3000);

        // Hueco antiguo de 1 palabra (cccc) frente a hueco nuevo de 2: no se emparejan por posición.
        var result = Merge(current, "aaaa bbbb xxxx yyyy");

        AssertWord(result.Lines, 0, 0, 1000, 2000);
        AssertWord(result.Lines, 0, 1, 2000, 3500);
        AssertUnsynced(result.Lines, 0, 2);
        AssertUnsynced(result.Lines, 0, 3);
        Assert.Equal(1, result.LostSyncedWords);
    }

    // ---- M5 ----

    [Fact]
    public void M5_a_line_is_trusted_when_at_least_half_of_its_words_are_anchors()
    {
        var current = Sync("uno dos tres cuatro", 1000, 2000, 3000, 4000);

        var half = Merge(current, "uno dos xxx yyy");        // 2 de 4
        var fewer = Merge(current, "uno xxx yyy zzz");       // 1 de 4, sin sustituciones válidas

        // En una línea fiable también heredan las sustituciones: "xxx" hereda los tiempos de "tres".
        Assert.Equal(4, half.PreservedSyncedWords);
        Assert.Equal(1000, half.Lines[0].Words[0].StartMs);
        Assert.Equal(3000, half.Lines[0].Words[2].StartMs);
        Assert.Equal(0, fewer.PreservedSyncedWords);
        AssertUnsynced(fewer.Lines, 0, 0);       // una línea no fiable no hereda ni sus anclas
    }

    [Fact]
    public void M5_fallback_trusts_a_whole_line_of_near_misses()
    {
        var current = Sync("uno dos tres", 1000, 2000, 3000);

        var result = Merge(current, "uno dxs trxs");   // 1 ancla de 3; dos/dxs y tres/trxs a distancia 1

        Assert.Equal(3, result.PreservedSyncedWords);
        Assert.Equal(0, result.LostSyncedWords);
        AssertWord(result.Lines, 0, 1, 2000, 3000);
    }

    [Fact]
    public void M5_distance_two_needs_both_keys_of_four_or_more_characters()
    {
        var current = Sync("sol mundo cruel", 1000, 2000, 3000);

        var longKeys = Merge(current, "sol mxndx crxel");   // mundo/mxndx y cruel/crxel: distancia 2, claves de 5
        var shortKey = Merge(Sync("sol dos mar", 1000, 2000, 3000), "sol dxx mxr");   // dos/dxx: distancia 2, clave de 3

        Assert.Equal(3, longKeys.PreservedSyncedWords);
        Assert.Equal(0, shortKey.PreservedSyncedWords);
    }

    [Fact]
    public void M5_distance_three_is_never_a_near_miss()
    {
        var current = Sync("sol mundo cruel", 1000, 2000, 3000);

        var result = Merge(current, "sol mxxxo crxxl");   // mundo/mxxxo: distancia 3

        Assert.Equal(0, result.PreservedSyncedWords);
    }

    [Fact]
    public void M5_fallback_allows_at_most_two_non_anchor_words()
    {
        var current = Sync("uno dos tres", 1000, 2000, 3000);

        var result = Merge(current, "uns dxs trxs");   // 0 anclas: tres sustituciones, todas casi aciertos

        Assert.Equal(0, result.PreservedSyncedWords);
        Assert.Equal(3, result.LostSyncedWords);
    }

    [Fact]
    public void M5_fallback_requires_the_partners_to_be_exactly_one_whole_old_line()
    {
        var current = Sync("aaaa\nbbbb cccc", 1000, 2000, 3000);

        var result = Merge(current, "aaax bbbx\ncccc");

        AssertUnsynced(result.Lines, 0, 0);
        AssertUnsynced(result.Lines, 0, 1);
        AssertWord(result.Lines, 1, 0, 3000, 4500);
        Assert.Equal(1, result.PreservedSyncedWords);
        Assert.Equal(2, result.LostSyncedWords);
    }

    [Fact]
    public void M5_fallback_works_for_a_two_word_line_of_near_misses()
    {
        var current = Sync("aaaa bbbb\ncccc", 1000, 2000, 3000);

        var result = Merge(current, "aaax bbbx\ncccc");

        Assert.Equal(3, result.PreservedSyncedWords);
        AssertWord(result.Lines, 0, 0, 1000, 2000);
    }

    // ---- M6 ----

    [Fact]
    public void M6_a_kept_end_is_not_re_derived_when_the_successor_is_the_same()
    {
        var current = SongE1Final();
        current[0].Words[0].EndMs = 10300;   // fin más corto que el inicio de la siguiente: es lo que había

        var result = Merge(current, LyricsParser.ToText(current).Replace("Hola", "Hola,"));

        AssertWord(result.Lines, 0, 0, 10000, 10300);
    }

    [Fact]
    public void M6_re_derivation_uses_the_new_sheet()
    {
        var current = SongE1Final();

        var result = Merge(current, "Hola mundo cruel\nAdiós luna\nExtra\n\nVuelve ya");

        // luna deja de tener a "Vuelve" como siguiente: min(12500 + 1500, Vuelve@20000) = 14000
        AssertWord(result.Lines, 1, 1, 12500, 14000);
        AssertUnsynced(result.Lines, 2, 0);
    }
}
