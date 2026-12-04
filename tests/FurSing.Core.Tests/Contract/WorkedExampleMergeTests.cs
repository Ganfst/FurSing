using FurSing.Core.Lyrics;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>Ejemplos de mezcla X1 a X12 del contrato, comprobando estructura y todos los tiempos.</summary>
public class WorkedExampleMergeTests
{
    private static void Check(LyricsMergeResult result, string text, int preserved, int lost, bool unchanged, params (int? S, int? E)[] times)
    {
        AssertStructure(result.Lines, text);
        AssertTimes(result.Lines, times);
        Assert.Equal(preserved, result.PreservedSyncedWords);
        Assert.Equal(lost, result.LostSyncedWords);
        Assert.Equal(unchanged, result.IsUnchanged);
    }

    [Fact]
    public void X1_typo_in_a_middle_word_keeps_everything()
    {
        // Prefijo: hola. Sufijo: cruel adios luna vuelve ya. Medio 1x1 (mundo / mnudo): sustitución.
        // Línea L0: w=3, x=2 (hola, cruel): 4 >= 3, confiable. Todos los sucesores se corresponden: todos conservan fin.
        const string text = "Hola mnudo cruel\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 7, 0, false, E1Final);
    }

    [Fact]
    public void X2_inserted_line_creates_unsynced_words_and_cruel_is_clipped_by_adios()
    {
        // Prefijo hola mundo cruel; sufijo adios luna vuelve ya; las dos palabras nuevas quedan sin anclas ni sustitución.
        // cruel: su sucesora ya no es la pareja de Adiós, se re-deriva: min(10900 + 1500, Adiós@12000) = 12000.
        const string text = "Hola mundo cruel\nNueva línea\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 7, 0, false,
            (10000, 10400), (10400, 10900), (10900, 12000), U, U, (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void X3_deleting_the_last_line_loses_two()
    {
        // Prefijo de 5 palabras; luna ya no es la última de las dos hojas: se re-deriva 12500 + 1500 = 14000.
        const string text = "Hola mundo cruel\nAdiós luna";
        Check(Merge(Song(E1Final), text), text, 5, 2, false,
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000));
    }

    [Fact]
    public void X4_splitting_a_word_loses_one_and_rederives_the_previous_end()
    {
        // Medio 1x2 (mundo / mun do): sin anclas y sin sustitución (1 != 2). L0: w=4, x=2, 4 >= 4 confiable.
        // Hola: sucesora mun no es pareja de mundo: min(10000 + 1500, cruel@10900) = 10900.
        const string text = "Hola mun do cruel\nAdiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 6, 1, false,
            (10000, 10900), U, U, (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void X5_swapped_lines_lose_the_two_words_of_the_moved_line()
    {
        // Prefijo vacío; sufijo vuelve ya; medio 5x5: el máximo de pares iguales es 3 (hola mundo cruel).
        // 'Adiós luna' nueva: x=0 y no está pareada: no confiable. cruel: su sucesora Vuelve no es la pareja de Adiós:
        // min(10900 + 1500, Vuelve@20000) = 12400.
        const string text = "Adiós luna\nHola mundo cruel\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 5, 2, false,
            U, U, (10000, 10400), (10400, 10900), (10900, 12400), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void X6_removing_a_line_break_loses_nothing()
    {
        // Prefijo de 7 palabras: todas se emparejan y todos los sucesores corresponden: nada cambia.
        const string text = "Hola mundo cruel Adiós luna\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 7, 0, false, E1Final);
    }

    [Fact]
    public void X7_deleting_the_first_word_shifts_the_alignment_not_the_times()
    {
        // I love you -> love you so. Anclas love(old1,new0) y you(old2,new1): 2*2 >= 3, confiable.
        // love: sucesora you es la pareja de you: conserva 1800. you: sucesora 'so' no tiene pareja: 1800 + 1500 = 3300.
        var current = Sheet("I love you", (1000, 1400), (1400, 1800), (1800, 3300));
        const string text = "love you so";
        Check(Merge(current, text), text, 2, 1, false, (1400, 1800), (1800, 3300), U);
    }

    [Fact]
    public void X8_case_and_punctuation_do_not_matter_for_repeated_words()
    {
        // Tres palabras de clave 'oh': prefijo común de 3. Todo se conserva, la última conserva su fin.
        var current = Sheet("oh oh oh", (1000, 2000), (2000, 3000), (3000, 4500));
        const string text = "Oh oh oh!";
        Check(Merge(current, text), text, 3, 0, false, (1000, 2000), (2000, 3000), (3000, 4500));
    }

    [Fact]
    public void X9_unrelated_replacement_of_a_line_loses_two()
    {
        // Medio 2x2 sin pares iguales: sustituciones adios-otra, luna-vez. x=0, w-x=2 pero 'adios'/'otra' no es casi-fallo.
        // cruel: sucesora sin pareja que arrastre: min(10900 + 1500, Vuelve@20000) = 12400.
        const string text = "Hola mundo cruel\nOtra vez\n\nVuelve ya";
        Check(Merge(Song(E1Final), text), text, 5, 2, false,
            (10000, 10400), (10400, 10900), (10900, 12400), U, U, (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void X10_one_word_line_typo_fix_keeps_timing()
    {
        // Vuelbe / Vuelve: distancia 1, la pareja es una línea completa de 1 palabra: confiable.
        var current = Sheet("Hola mundo cruel\nVuelbe\nAdiós luna",
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (20000, 20600), (20600, 22100));
        const string text = "Hola mundo cruel\nVuelve\nAdiós luna";
        Check(Merge(current, text), text, 6, 0, false,
            (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (20000, 20600), (20600, 22100));
    }

    [Fact]
    public void X11_unrelated_text_clears_everything()
    {
        // Ninguna clave en común: ni anclas ni sustituciones (7 != 9 en el medio).
        const string text = "Uno dos tres cuatro\nCinco seis\n\nOcho nueve diez";
        Check(Merge(Song(E1Final), text), text, 0, 7, false);
    }

    [Theory]
    [InlineData("Hola mundo cruel\nAdiós luna\n\nVuelve ya")]
    [InlineData("Hola   mundo\tcruel  \n  Adiós luna \n\n\n\nVuelve ya\n\n")]
    public void X12_same_text_or_white_space_only_is_unchanged(string text)
    {
        // Parse normaliza el espacio en blanco: misma estructura, mismos textos.
        Check(Merge(Song(E1Final), text), text, 7, 0, true, E1Final);
    }
}
