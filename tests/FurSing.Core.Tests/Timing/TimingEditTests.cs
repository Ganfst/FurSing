using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>
/// Ajuste fino sobre la letra de referencia ya sincronizada (E1): Hola 10000-10400, mundo 10400-10900,
/// cruel 10900-12000 / Adiós 12000-12500, luna 12500-14000 / Vuelve 20000-20600, ya 20600-22100.
/// </summary>
public class TimingEditTests
{
    private static readonly WordRef Hola = new(0, 0);
    private static readonly WordRef Mundo = new(0, 1);
    private static readonly WordRef Adios = new(1, 0);
    private static readonly WordRef Luna = new(1, 1);
    private static readonly WordRef Vuelve = new(2, 0);
    private static readonly WordRef Ya = new(2, 1);

    [Theory]
    [InlineData(10300)]   // antes: la anterior se acorta
    [InlineData(10600)]   // después: la anterior se alarga
    public void MoveStart_drags_the_shared_boundary_with_the_previous_word_of_the_phrase(int target)
    {
        var lines = SongE1Final();

        Assert.Equal(target, TimingEdit.MoveStart(lines, Mundo, target));

        AssertWord(lines, 0, 0, 10000, target);
        AssertWord(lines, 0, 1, target, 10900);
        AssertWord(lines, 0, 2, 10900, 12000);   // la siguiente no se toca
        AssertNormalForm(lines);
    }

    [Fact]
    public void MoveStart_stops_50_ms_after_the_previous_start_and_50_ms_before_its_own_end()
    {
        var lines = SongE1Final();
        Assert.Equal(10050, TimingEdit.MoveStart(lines, Mundo, 9000));
        AssertWord(lines, 0, 0, 10000, 10050);

        lines = SongE1Final();
        Assert.Equal(10850, TimingEdit.MoveStart(lines, Mundo, 20000));
        AssertWord(lines, 0, 1, 10850, 10900);
        AssertNormalForm(lines);
    }

    [Fact]
    public void MoveStart_of_the_first_word_stops_at_zero()
    {
        var lines = SongE1Final();
        Assert.Equal(0, TimingEdit.MoveStart(lines, Hola, -500));
        AssertWord(lines, 0, 0, 0, 10400);
    }

    [Fact]
    public void MoveStart_only_trims_the_last_word_of_the_previous_phrase()
    {
        // cruel termina en 12000, justo donde empieza Adiós, pero es de otra frase.
        var later = SongE1Final();
        TimingEdit.MoveStart(later, Adios, 12300);
        AssertWord(later, 0, 2, 10900, 12000);   // no se alarga
        AssertWord(later, 1, 0, 12300, 12500);

        var earlier = SongE1Final();
        TimingEdit.MoveStart(earlier, Adios, 11500);
        AssertWord(earlier, 0, 2, 10900, 11500);   // se recorta
        AssertWord(earlier, 1, 0, 11500, 12500);
        AssertNormalForm(earlier);
    }

    [Fact]
    public void MoveStart_leaves_a_previous_word_that_does_not_reach_it_alone()
    {
        var lines = SongE1Final();
        TimingEdit.MoveStart(lines, Vuelve, 19000);
        AssertWord(lines, 1, 1, 12500, 14000);
        AssertWord(lines, 2, 0, 19000, 20600);
    }

    [Theory]
    [InlineData(19000, 19000)]
    [InlineData(25000, 20000)]   // tope: el inicio de la siguiente
    [InlineData(12000, 12550)]   // tope: 50 ms de duración mínima
    public void MoveEnd_stays_between_its_start_and_the_next_word(int target, int expected)
    {
        var lines = SongE1Final();

        Assert.Equal(expected, TimingEdit.MoveEnd(lines, Luna, target, Duration));

        AssertWord(lines, 1, 1, 12500, expected);
        AssertWord(lines, 2, 0, 20000, 20600);   // la siguiente no se toca
        AssertNormalForm(lines);
    }

    [Fact]
    public void MoveEnd_can_open_a_pause_inside_a_phrase()
    {
        var lines = SongE1Final();
        TimingEdit.MoveEnd(lines, Hola, 10200, Duration);
        AssertWord(lines, 0, 0, 10000, 10200);
        AssertWord(lines, 0, 1, 10400, 10900);
    }

    [Fact]
    public void MoveEnd_of_the_last_word_stops_at_the_audio_end_when_it_is_known()
    {
        var lines = SongE1Final();
        Assert.Equal(Duration, TimingEdit.MoveEnd(lines, Ya, 70000, Duration));
        Assert.Equal(70000, TimingEdit.MoveEnd(lines, Ya, 70000, durationMs: 0));

        // Con un audio más corto que el fin actual no se obliga a recortar.
        Assert.Equal(70000, TimingEdit.MoveEnd(lines, Ya, 70000, durationMs: 30000));
    }

    [Fact]
    public void ShiftWord_keeps_the_duration_and_stops_at_the_neighbours()
    {
        var lines = SongE1Final();
        Assert.Equal(1000, TimingEdit.ShiftWord(lines, Luna, 1000, Duration));
        AssertWord(lines, 1, 1, 13500, 15000);
        AssertWord(lines, 1, 0, 12000, 13500);   // el borde compartido la acompaña

        lines = SongE1Final();
        Assert.Equal(-450, TimingEdit.ShiftWord(lines, Luna, -1000, Duration));
        AssertWord(lines, 1, 1, 12050, 13550);
        AssertWord(lines, 1, 0, 12000, 12050);

        lines = SongE1Final();
        Assert.Equal(6000, TimingEdit.ShiftWord(lines, Luna, 9000, Duration));   // tope: el inicio de Vuelve
        AssertWord(lines, 1, 1, 18500, 20000);
        AssertNormalForm(lines);
    }

    [Fact]
    public void ShiftWord_cannot_push_a_word_that_touches_the_next_one()
    {
        var lines = SongE1Final();
        var before = Snapshot(lines);

        Assert.Equal(0, TimingEdit.ShiftWord(lines, Mundo, 300, Duration));

        Assert.Equal(before, Snapshot(lines));
    }

    [Fact]
    public void ShiftLine_moves_every_word_of_the_phrase_together()
    {
        var lines = SongE1Final();

        Assert.Equal(3000, TimingEdit.ShiftLine(lines, 1, 3000, Duration));

        AssertWord(lines, 1, 0, 15000, 15500);
        AssertWord(lines, 1, 1, 15500, 17000);
        AssertWord(lines, 0, 2, 10900, 12000);   // la frase anterior no se alarga
        AssertWord(lines, 2, 0, 20000, 20600);
        AssertNormalForm(lines);
    }

    [Fact]
    public void ShiftLine_stops_at_the_neighbouring_phrases()
    {
        var later = SongE1Final();
        Assert.Equal(6000, TimingEdit.ShiftLine(later, 1, 10000, Duration));
        AssertWord(later, 1, 1, 18500, 20000);

        var earlier = SongE1Final();
        Assert.Equal(-1050, TimingEdit.ShiftLine(earlier, 1, -5000, Duration));
        AssertWord(earlier, 1, 0, 10950, 11450);
        AssertWord(earlier, 0, 2, 10900, 10950);   // la última palabra de la frase anterior se recorta
        AssertNormalForm(earlier);
    }

    [Fact]
    public void ShiftLine_ignores_unsynced_words_and_phrases()
    {
        var lines = SongE1Final();
        LyricsTiming.ClearFrom(lines, Luna, Options());

        Assert.Equal(0, TimingEdit.ShiftLine(lines, 2, 500, Duration));   // frase sin tiempos
        Assert.Equal(500, TimingEdit.ShiftLine(lines, 1, 500, Duration));  // solo Adiós está marcada

        AssertWord(lines, 1, 0, 12500, 14000);
        AssertUnsynced(lines, 1, 1);
        AssertNormalForm(lines);
    }

    [Fact]
    public void Editing_an_unsynced_or_missing_word_is_rejected()
    {
        var lines = Song();

        Assert.Throws<InvalidOperationException>(() => TimingEdit.MoveStart(lines, Hola, 100));
        Assert.Throws<InvalidOperationException>(() => TimingEdit.MoveEnd(lines, Hola, 100, Duration));
        Assert.Throws<InvalidOperationException>(() => TimingEdit.ShiftWord(lines, Hola, 100, Duration));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimingEdit.MoveStart(lines, new WordRef(9, 0), 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimingEdit.ShiftLine(lines, 9, 100, Duration));
    }

    [Fact]
    public void Random_edits_keep_the_normal_form_the_word_order_and_the_unsynced_words()
    {
        var random = new Random(20261126);

        for (var run = 0; run < 200; run++)
        {
            var lines = SongE1Final();
            if (run % 3 == 0)
                LyricsTiming.ClearWord(lines, new WordRef(random.Next(3), 0), Options());   // un hueco

            for (var step = 0; step < 40; step++)
            {
                var line = random.Next(lines.Count);
                var word = new WordRef(line, random.Next(lines[line].Words.Count));
                var synced = lines[word.Line].Words[word.Word].StartMs is not null;
                var unsyncedBefore = lines.SelectMany(l => l.Words).Count(w => w.StartMs is null);
                var amount = random.Next(-4000, 4001);

                switch (random.Next(4))
                {
                    case 0 when synced:
                        TimingEdit.MoveStart(lines, word, lines[word.Line].Words[word.Word].StartMs!.Value + amount);
                        break;
                    case 1 when synced:
                        TimingEdit.MoveEnd(lines, word, lines[word.Line].Words[word.Word].EndMs!.Value + amount, Duration);
                        break;
                    case 2 when synced:
                        TimingEdit.ShiftWord(lines, word, amount, Duration);
                        break;
                    default:
                        TimingEdit.ShiftLine(lines, line, amount, Duration);
                        break;
                }

                AssertNormalForm(lines, $"run {run}, step {step}");
                Assert.Equal(unsyncedBefore, lines.SelectMany(l => l.Words).Count(w => w.StartMs is null));
                Assert.All(lines.SelectMany(l => l.Words), w => Assert.True(w.EndMs is null || w.EndMs <= Duration));
            }
        }
    }

    [Fact]
    public void A_snapshot_restores_the_timings_it_captured()
    {
        var lines = SongE1Final();
        var before = Snapshot(lines);
        var snapshot = TimingSnapshot.Capture(lines);

        TimingEdit.ShiftLine(lines, 1, 2000, Duration);
        TimingEdit.MoveStart(lines, Mundo, 10200);
        Assert.NotEqual(before, Snapshot(lines));

        Assert.True(snapshot.Restore(lines));
        Assert.Equal(before, Snapshot(lines));
    }

    [Fact]
    public void A_snapshot_refuses_a_lyric_sheet_with_another_shape()
    {
        var snapshot = TimingSnapshot.Capture(SongE1Final());
        var other = SongE1Final();
        other[0].Words.Add(new LyricWord { Text = "extra" });
        var before = Snapshot(other);

        Assert.False(snapshot.Restore(other));
        Assert.Equal(before, Snapshot(other));
    }
}
