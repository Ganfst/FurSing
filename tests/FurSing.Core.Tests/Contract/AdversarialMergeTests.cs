using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Casos adversos de <c>LyricsMerge</c>: claves, palabras repetidas, saltos de línea, errores tipográficos y límites.</summary>
public class AdversarialMergeTests
{
    private static void Check(LyricsMergeResult result, string text, int preserved, int lost, params (int? S, int? E)[] times)
    {
        AssertStructure(result.Lines, text);
        AssertTimes(result.Lines, times);
        Assert.Equal(preserved, result.PreservedSyncedWords);
        Assert.Equal(lost, result.LostSyncedWords);
    }

    // ---------- Claves ----------

    [Theory]
    [InlineData("Adiós", "adios")]
    [InlineData("adios", "adios")]
    [InlineData("¡ADIÓS!", "adios")]
    [InlineData("Ñandú", "nandu")]
    [InlineData("Don't", "dont")]
    [InlineData("a-b", "ab")]
    [InlineData("ÉÈË", "eee")]
    [InlineData("I", "i")]
    [InlineData("123", "123")]
    [InlineData("¡¡!!", "¡¡!!")]
    [InlineData("♪", "♪")]
    [InlineData("", "")]
    public void GetWordKey_table(string text, string expected)
    {
        Assert.Equal(expected, LyricsMerge.GetWordKey(text));
    }

    // ---------- Palabras repetidas ----------

    private static List<LyricLine> Las() => Sheet("la la la la", (1000, 2000), (2000, 3000), (3000, 4000), (4000, 5500));

    [Fact]
    public void Repeated_words_appending_one_rederives_the_old_last_end_with_the_cap()
    {
        // Prefijo de 4. La cuarta ya no es la última de ambas hojas: se re-deriva 4000 + 3000 (tope 3000) = 7000.
        const string text = "la la la la la";
        Check(Merge(Las(), text, Opt(60000, 3000)), text, 4, 0, (1000, 2000), (2000, 3000), (3000, 4000), (4000, 7000), U);
    }

    [Fact]
    public void Repeated_words_removing_one_keeps_the_first_three_and_rederives_the_last_end()
    {
        // Prefijo de 3. La tercera pasa a ser la última de la nueva y no de la vieja: 3000 + 1500 = 4500 (no 4000).
        const string text = "la la la";
        Check(Merge(Las(), text), text, 3, 1, (1000, 2000), (2000, 3000), (3000, 4500));
    }

    [Fact]
    public void Repeated_pattern_extended_keeps_all_old_times()
    {
        var current = Sheet("a b a b", (1000, 1500), (1500, 2000), (2000, 2500), (2500, 4000));
        const string text = "a b a b a b";
        // Prefijo de 4; las dos nuevas sin marcar; la cuarta: 2500 + 1500 = 4000.
        Check(Merge(current, text), text, 4, 0, (1000, 1500), (1500, 2000), (2000, 2500), (2500, 4000), U, U);
    }

    [Fact]
    public void Traceback_tie_prefers_skipping_old_words_so_the_later_old_match_is_used()
    {
        // Medio 3x3 (a b a / b a b): dos alineaciones con 2 pares iguales. Desde el inicio la diagonal a-b no es óptima
        // (daría 1 par), así que se salta la vieja 'a' y se emparejan old1-new0 y old2-new1.
        // Línea: w=3, x=2, confiable. b conserva su fin (su sucesora es pareja); la 'a' de old2 deja de ser última:
        // 2000 + 1500 = 3500. La tercera palabra nueva queda sin marcar.
        var current = Sheet("a b a", (1000, 1500), (1500, 2000), (2000, 3500));
        const string text = "b a b";
        Check(Merge(current, text), text, 2, 1, (1500, 2000), (2000, 3500), U);
    }

    [Fact]
    public void Traceback_tie_with_two_words_swapped_keeps_the_second_old_word()
    {
        // a b -> b a: un solo par posible; se salta la vieja 'a' (saltar vieja antes que saltar nueva): b conserva el 1500.
        // w=2, x=1: 2 >= 2 confiable. b: sucesora 'a' no es pareja de nada: 1500 + 1500 = 3000.
        var current = Sheet("a b", (1000, 1500), (1500, 2500));
        const string text = "b a";
        Check(Merge(current, text), text, 1, 1, (1500, 3000), U);
    }

    // ---------- Saltos de línea y estructura ----------

    [Fact]
    public void Splitting_a_line_keeps_all_times()
    {
        const string text = "Hola mundo\ncruel Adiós luna\n\nVuelve ya";
        var r = Merge(Song(E1Final), text);
        Check(r, text, 7, 0, E1Final);
        Assert.False(r.IsUnchanged);
        Assert.False(r.Lines[1].StartsStanza);
    }

    [Fact]
    public void Joining_two_stanzas_into_one_keeps_all_times()
    {
        const string text = "Hola mundo cruel\nAdiós luna\nVuelve ya";
        var r = Merge(Song(E1Final), text);
        Check(r, text, 7, 0, E1Final);
        // Mismos textos y recuento de palabras, pero distinto StartsStanza: hay cambio.
        Assert.False(r.IsUnchanged);
        Assert.False(r.Lines[2].StartsStanza);
    }

    [Fact]
    public void Deleting_a_middle_line_loses_its_words_and_cruel_is_clipped_by_the_next_phrase()
    {
        const string text = "Hola mundo cruel\n\nVuelve ya";
        // cruel: sucesora Vuelve no es la pareja de Adiós: min(10900 + 1500, Vuelve@20000) = 12400.
        Check(Merge(Song(E1Final), text), text, 5, 2, (10000, 10400), (10400, 10900), (10900, 12400), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Inserting_a_word_at_the_start_keeps_everything()
    {
        const string text = "Ay Hola mundo cruel\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 7, 0, U, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Deleting_the_first_word_loses_only_that_word()
    {
        const string text = "mundo cruel\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 6, 1, (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Only_a_stanza_flag_or_a_case_change_is_not_unchanged()
    {
        var r = Merge(Song(E1Final), "hola mundo cruel\nadiós luna\n\nvuelve ya");
        Assert.False(r.IsUnchanged);
        Assert.Equal(7, r.PreservedSyncedWords);
        AssertTimes(r.Lines, E1Final);
    }

    [Fact]
    public void Empty_sheets()
    {
        var r = LyricsMerge.Merge(new List<LyricLine>(), new List<LyricLine>(), Opt());
        Assert.Empty(r.Lines);
        Assert.Equal(0, r.PreservedSyncedWords);
        Assert.Equal(0, r.LostSyncedWords);
        Assert.True(r.IsUnchanged);

        r = Merge(Song(E1Final), "");
        Assert.Empty(r.Lines);
        Assert.Equal(7, r.LostSyncedWords);
        Assert.False(r.IsUnchanged);

        r = Merge(new List<LyricLine>(), "Hola mundo");
        AssertStructure(r.Lines, "Hola mundo");
        AssertTimes(r.Lines);
        Assert.Equal(0, r.PreservedSyncedWords);
        Assert.Equal(0, r.LostSyncedWords);
        Assert.False(r.IsUnchanged);
    }

    [Fact]
    public void Partially_synced_sheet_with_the_same_text_keeps_holes_and_ends()
    {
        var current = Song((10000, 10900), U, (10900, 12400));
        const string text = "Hola mundo cruel\nAdiós luna\n\nVuelve ya";
        var r = Merge(current, text);
        Check(r, text, 2, 0, (10000, 10900), U, (10900, 12400));
        Assert.True(r.IsUnchanged);
    }

    [Fact]
    public void Current_with_zero_word_lines_is_handled()
    {
        var current = new List<LyricLine>
        {
            new() { StartsStanza = true, Words = [new LyricWord { Text = "Hola", StartMs = 1000, EndMs = 2000 }, new LyricWord { Text = "mundo", StartMs = 2000, EndMs = 3500 }] },
            new(),
            new() { Words = [new LyricWord { Text = "cruel", StartMs = 5000, EndMs = 6500 }] },
        };
        const string text = "Hola mundo\ncruel";
        var r = Merge(current, text);
        Check(r, text, 3, 0, (1000, 2000), (2000, 3500), (5000, 6500));
    }

    // ---------- Errores tipográficos ----------

    private static List<LyricLine> OneWordLine(string word, string? second = null) =>
        second is null
            ? Sheet($"Hola mundo cruel\n{word}\nAdiós luna",
                (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (20000, 20600), (20600, 22100))
            : Sheet($"Hola mundo cruel\n{word}\n{second}\nAdiós luna",
                (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (20000, 20600), (20600, 22100));

    [Theory]
    [InlineData("Vuelbe", "Vuelve", true)]     // distancia 1
    [InlineData("Vuelbe", "Vuelva", true)]     // distancia 2, claves de 6 y 6
    [InlineData("Vuelbe", "Vuelxyz", false)]   // distancia 3
    [InlineData("Mar", "Mara", true)]          // distancia 1, clave de 3
    [InlineData("Mar", "Mir", true)]           // distancia 1
    [InlineData("Mar", "Mio", false)]          // distancia 2 con claves de 3
    [InlineData("Casa", "Cosi", true)]         // distancia 2 con claves de 4 y 4
    [InlineData("Casa", "Cosa", true)]
    [InlineData("Casa", "Xyzw", false)]        // distancia 4
    [InlineData("Pan", "Pons", false)]         // distancia 2, una clave de 3
    [InlineData("Pons", "Pan", false)]
    public void Near_miss_boundary_in_a_one_word_line(string oldWord, string newWord, bool trusted)
    {
        var text = $"Hola mundo cruel\n{newWord}\nAdiós luna";
        var r = Merge(OneWordLine(oldWord), text);
        AssertStructure(r.Lines, text);
        if (trusted)
        {
            AssertTimes(r.Lines, (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (20000, 20600), (20600, 22100));
            Assert.Equal(6, r.PreservedSyncedWords);
            Assert.Equal(0, r.LostSyncedWords);
        }
        else
        {
            // cruel: la sucesora no arrastra nada: min(10900 + 1500, Adiós@20000) = 12400.
            AssertTimes(r.Lines, (10000, 10400), (10400, 10900), (10900, 12400), U, (20000, 20600), (20600, 22100));
            Assert.Equal(5, r.PreservedSyncedWords);
            Assert.Equal(1, r.LostSyncedWords);
        }
    }

    [Fact]
    public void Two_one_word_lines_edited_into_one_two_word_line_are_not_trusted()
    {
        // Las parejas no forman una línea vieja completa (cada una tiene 1 palabra y la línea nueva tiene 2).
        const string text = "Hola mundo cruel\nSal Mir\nAdiós luna";
        var r = Merge(OneWordLine("Sol", "Mar"), text);
        Check(r, text, 5, 2, (10000, 10400), (10400, 10900), (10900, 12400), U, U, (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Three_word_line_with_two_typos_is_trusted()
    {
        // hola/hlao (d=2, 4 y 4) y mundo/mnudo (d=2, 5 y 5); x=1 (cruel), w-x=2, línea vieja completa de 3.
        const string text = "Hlao mnudo cruel\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 7, 0, E1Final);
    }

    [Fact]
    public void Three_word_line_with_three_typos_is_not_trusted()
    {
        // x=0 y w-x=3 > 2: nada se arrastra. Adiós y luna conservan su tiempo (sus sucesoras son parejas).
        const string text = "Hlao mnudo crlue\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 4, 3, U, U, U, (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Three_word_line_with_one_short_key_substitution_at_distance_one_is_trusted()
    {
        var current = Sheet("Hola mundo cruel\nSol y mar\n\nVuelve ya",
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (13000, 14000), (20000, 20600), (20600, 22100));
        const string text = "Hola mundo cruel\nSal y mir\n\nVuelve ya";
        Check(Merge(current, text), text, 8, 0,
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (13000, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void Untrusted_line_does_not_even_carry_its_anchors()
    {
        var current = Sheet("Hola mundo cruel\nSol y mar\n\nVuelve ya",
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 13000), (13000, 14000), (20000, 20600), (20600, 22100));
        // 'y' es ancla pero la línea tiene x=1 de w=3 (2 < 3) y 'mar'/'mio' son claves de 3 con distancia 2.
        const string text = "Hola mundo cruel\nSal y mio\n\nVuelve ya";
        Check(Merge(current, text), text, 5, 3, (10000, 10400), (10400, 10900), (10900, 12400), U, U, U, (20000, 20600), (20600, 22100));
    }

    // ---------- Límite de alineación ----------

    [Theory]
    [InlineData(36, true)]
    [InlineData(35, false)]
    [InlineData(1, false)]
    [InlineData(0, false)]
    public void Alignment_cell_limit_boundary_for_swapped_lines(int cells, bool aligned)
    {
        // Medio de 5 x 5: (5 + 1) * (5 + 1) = 36 celdas.
        const string text = "Adiós luna\nHola mundo cruel\n\nVuelve ya";
        var r = Merge(Song(E1Final), text, maxCells: cells);
        AssertStructure(r.Lines, text);
        if (aligned)
        {
            AssertTimes(r.Lines, U, U, (10000, 10400), (10400, 10900), (10900, 12400), (20000, 20600), (20600, 22100));
            Assert.Equal(5, r.PreservedSyncedWords);
        }
        else
        {
            AssertTimes(r.Lines, U, U, U, U, U, (20000, 20600), (20600, 22100));
            Assert.Equal(2, r.PreservedSyncedWords);
            Assert.Equal(5, r.LostSyncedWords);
        }
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Skipped_middle_also_contributes_no_substitutions(int cells, bool aligned)
    {
        // mundo/mnudo: (1 + 1) * (1 + 1) = 4 celdas. Sin alinear no hay sustitución y Hola se re-deriva a 10900.
        const string text = "Hola mnudo cruel\nAdiós luna\n\nVuelve ya";
        var r = Merge(Song(E1Final), text, maxCells: cells);
        AssertStructure(r.Lines, text);
        if (aligned)
        {
            AssertTimes(r.Lines, E1Final);
            Assert.Equal(7, r.PreservedSyncedWords);
        }
        else
        {
            AssertTimes(r.Lines, (10000, 10900), U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
            Assert.Equal(6, r.PreservedSyncedWords);
            Assert.Equal(1, r.LostSyncedWords);
        }
    }

    [Theory]
    [InlineData(1999, true)]
    [InlineData(2000, false)]
    public void Default_limit_is_four_million_cells(int words, bool aligned)
    {
        // Todas las claves distintas. Nueva hoja = 'z' + las viejas menos la última: ni prefijo ni sufijo,
        // medio de words x words. (words + 1)^2 = 4.000.000 se alinea; 4.004.001 no.
        var oldTexts = Enumerable.Range(0, words).Select(i => $"w{i}").ToList();
        var current = Sheet(string.Join(' ', oldTexts));
        var flat = Flat(current);
        for (var i = 0; i < words; i++)
        {
            flat[i].StartMs = 1000 + i * 100;
            flat[i].EndMs = i + 1 < words ? 1000 + (i + 1) * 100 : 1000 + i * 100 + 1500;
        }

        var text = "z " + string.Join(' ', oldTexts.Take(words - 1));
        var r = Merge(current, text, Opt(0));
        AssertStructure(r.Lines, text);
        NormalForm.AssertHolds(r.Lines);
        var res = Flat(r.Lines);
        Assert.Null(res[0].StartMs);
        if (aligned)
        {
            Assert.Equal(words - 1, r.PreservedSyncedWords);
            Assert.Equal(1, r.LostSyncedWords);
            Assert.Equal((1000, 1100), (res[1].StartMs!.Value, res[1].EndMs!.Value));
            var lastStart = 1000 + (words - 2) * 100;
            Assert.Equal((lastStart, lastStart + 1500), (res[^1].StartMs!.Value, res[^1].EndMs!.Value));
        }
        else
        {
            Assert.Equal(0, r.PreservedSyncedWords);
            Assert.Equal(words, r.LostSyncedWords);
            Assert.All(res, w => Assert.Null(w.StartMs));
        }
    }

    // ---------- Opciones, determinismo, entradas ----------

    [Fact]
    public void Merge_uses_the_options_for_rederived_ends()
    {
        var current = Sheet("I love you", (1000, 1400), (1400, 1800), (1800, 3300));
        const string text = "love you so";
        // you: 1800 + 300 (tope mínimo) = 2100.
        Check(Merge(current, text, Opt(60000, 300)), text, 2, 1, (1400, 1800), (1800, 2100), U);
        // Duración 2000: min(3300, 2000) = 2000 porque 2000 >= 1850.
        Check(Merge(current, text, Opt(2000)), text, 2, 1, (1400, 1800), (1800, 2000), U);
    }

    [Fact]
    public void Merge_is_deterministic_and_does_not_modify_or_reuse_its_inputs()
    {
        var current = Song(E1Final);
        var edited = LyricsParser.Parse("Adiós luna\nHola mundo cruel\n\nVuelve ya");
        var curBefore = Snap(current);
        var edBefore = Snap(edited);
        var curStanza = current.Select(l => l.StartsStanza).ToList();

        var a = LyricsMerge.Merge(current, edited, Opt());
        var b = LyricsMerge.Merge(current, edited, Opt());

        Assert.Equal(Snap(a.Lines), Snap(b.Lines));
        Assert.Equal(a.PreservedSyncedWords, b.PreservedSyncedWords);
        Assert.Equal(a.LostSyncedWords, b.LostSyncedWords);
        Assert.Equal(a.IsUnchanged, b.IsUnchanged);
        Assert.Equal(curBefore, Snap(current));
        Assert.Equal(edBefore, Snap(edited));
        Assert.Equal(curStanza, current.Select(l => l.StartsStanza).ToList());

        var inputs = current.Concat(edited).ToHashSet(ReferenceEqualityComparer.Instance);
        var inputWords = current.Concat(edited).SelectMany(l => l.Words).ToHashSet(ReferenceEqualityComparer.Instance);
        Assert.All(a.Lines, l => Assert.DoesNotContain(l, inputs));
        Assert.All(a.Lines.SelectMany(l => l.Words), w => Assert.DoesNotContain(w, inputWords));
        Assert.NotSame(a.Lines, b.Lines);
        Assert.All(edited.SelectMany(l => l.Words), w => { Assert.Null(w.StartMs); Assert.Null(w.EndMs); });
    }

    [Fact]
    public void Result_of_every_merge_is_in_normal_form()
    {
        var texts = new[]
        {
            "Hola mnudo cruel\nAdiós luna\n\nVuelve ya",
            "Hola mundo cruel\nNueva línea\nAdiós luna\n\nVuelve ya",
            "Adiós luna\nHola mundo cruel\n\nVuelve ya",
            "Hola mun do cruel\nAdiós luna\n\nVuelve ya",
            "Uno dos\nHola\nluna ya",
        };
        foreach (var text in texts)
        {
            var r = Merge(Song(E1Final), text);
            AssertStructure(r.Lines, text);
            NormalForm.AssertHolds(r.Lines);
        }
    }
}
