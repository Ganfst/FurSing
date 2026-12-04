using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Timing;

/// <summary>
/// Pruebas aleatorias con semilla fija: tras cualquier secuencia de operaciones la letra sigue en forma normal (N1 a N3).
/// </summary>
public sealed class NormalFormRandomizedTests
{
    private static readonly string[] Vocabulary =
        ["Hola", "mundo", "cruel", "Adiós", "luna", "Vuelve", "ya", "oh", "sol", "mar", "uno", "dos", "tres", "amor", "¡Fuego!"];

    private static List<LyricLine> RandomLyrics(Random random)
    {
        var lines = new List<LyricLine>();
        var lineCount = random.Next(1, 6);
        for (var l = 0; l < lineCount; l++)
        {
            var line = new LyricLine { StartsStanza = l == 0 || random.Next(4) == 0 };
            var wordCount = random.Next(1, 6);
            for (var w = 0; w < wordCount; w++)
                line.Words.Add(new LyricWord { Text = Vocabulary[random.Next(Vocabulary.Length)] });
            lines.Add(line);
        }

        return lines;
    }

    private static WordRef RandomWord(Random random, IReadOnlyList<LyricLine> lines)
    {
        var line = random.Next(lines.Count);
        return new WordRef(line, random.Next(lines[line].Words.Count));
    }

    private static int RandomTime(Random random, int durationMs)
    {
        var limit = durationMs > 0 ? durationMs + 300 : 30_000;
        // Muchas marcas caen cerca de las anteriores para ejercitar los rechazos y los huecos.
        return random.Next(4) == 0 ? random.Next(0, 400) : random.Next(0, limit);
    }

    [Fact]
    public void Random_operation_sequences_keep_the_normal_form()
    {
        var random = new Random(20240607);

        for (var round = 0; round < 300; round++)
        {
            var lines = RandomLyrics(random);
            var duration = random.Next(3) == 0 ? 0 : random.Next(2000, 30_000);
            var options = new TimingOptions(duration, random.Next(100, 12_000));
            var session = new SyncSession(lines, options, random.Next(-100, 1200));
            var log = new List<string>();

            for (var step = 0; step < 60; step++)
            {
                var before = Snapshot(lines);
                string operation;
                bool mustNotChange = false;

                switch (random.Next(9))
                {
                    case 0:
                    case 1:
                    {
                        var time = RandomTime(random, duration);
                        var guard = random.Next(2) == 0;
                        operation = $"Mark({time},{guard})";
                        var result = LyricsTiming.Mark(lines, time, options, guard);
                        mustNotChange = !result.IsAccepted;
                        break;
                    }

                    case 2:
                    {
                        var word = RandomWord(random, lines);
                        operation = $"ClearFrom{word}";
                        LyricsTiming.ClearFrom(lines, word, options);
                        break;
                    }

                    case 3:
                    case 4:
                    {
                        var word = RandomWord(random, lines);
                        operation = $"ClearWord{word}";
                        mustNotChange = lines[word.Line].Words[word.Word].StartMs is null;
                        LyricsTiming.ClearWord(lines, word, options);
                        break;
                    }

                    case 5:
                        operation = "Begin";
                        if (!session.IsRunning)
                        {
                            var plan = session.Begin(random.Next(-100, 31_000), random.Next(2) == 0);
                            mustNotChange = true;
                            Assert.Equal(plan.Outcome == SyncStartOutcome.Ready, session.IsRunning);
                        }

                        break;

                    case 6:
                    case 7:
                        operation = "Tap";
                        if (session.IsRunning)
                        {
                            var raw = RandomTime(random, duration);
                            var queue = random.Next(0, 600);
                            operation = $"Tap({raw},{queue})";
                            var result = session.Tap(raw, queue);
                            mustNotChange = !result.IsAccepted;
                        }

                        break;

                    default:
                        if (session.IsRunning && random.Next(3) > 0)
                        {
                            operation = "Undo";
                            var undo = session.Undo();
                            mustNotChange = undo is null;
                        }
                        else
                        {
                            operation = "Stop";
                            session.Stop();
                            mustNotChange = true;
                        }

                        break;
                }

                log.Add(operation);
                var context = $"ronda {round}, paso {step}: {string.Join(" ", log.TakeLast(6))}";
                AssertNormalForm(lines, context);
                if (mustNotChange)
                    Assert.True(before == Snapshot(lines), $"La operación no debía cambiar nada. {context}");
            }
        }
    }

    [Fact]
    public void Random_full_passes_end_with_every_word_synced_and_in_normal_form()
    {
        var random = new Random(777);

        for (var round = 0; round < 100; round++)
        {
            var lines = RandomLyrics(random);
            var options = new TimingOptions(0, random.Next(300, 5000));
            var session = new SyncSession(lines, options, random.Next(0, 300));
            session.Begin(0, false);
            var time = 100;

            while (session.IsRunning)
            {
                time += random.Next(1, 700);
                session.Tap(time + 300);
            }

            Assert.True(LyricsTiming.Count(lines).IsComplete, $"ronda {round}");
            AssertNormalForm(lines, $"ronda {round}");
        }
    }

    [Fact]
    public void Random_merges_keep_the_normal_form_and_the_edited_text()
    {
        var random = new Random(987654);

        for (var round = 0; round < 400; round++)
        {
            var lines = RandomLyrics(random);
            var duration = random.Next(3) == 0 ? 0 : random.Next(30_000, 60_000);
            var options = new TimingOptions(duration, random.Next(300, 6000));
            SyncRandomly(random, lines, options);
            AssertNormalForm(lines, $"preparación, ronda {round}");

            var editedLines = Edit(random, lines);
            var currentBefore = Snapshot(lines);
            var editedBefore = Snapshot(editedLines);
            var maxCells = random.Next(5) == 0 ? random.Next(1, 40) : LyricsMerge.DefaultMaxAlignmentCells;

            var result = LyricsMerge.Merge(lines, editedLines, options, maxCells);

            var context = $"ronda {round}: «{LyricsParser.ToText(lines).ReplaceLineEndings(" / ")}» -> «{LyricsParser.ToText(editedLines).ReplaceLineEndings(" / ")}»";
            AssertNormalForm(result.Lines, context);
            Assert.Equal(currentBefore, Snapshot(lines));
            Assert.Equal(editedBefore, Snapshot(editedLines));
            Assert.Equal(LyricsParser.ToText(editedLines), LyricsParser.ToText(result.Lines));
            Assert.Equal(editedLines.Select(l => l.StartsStanza), result.Lines.Select(l => l.StartsStanza));
            Assert.Equal(LyricsTiming.Count(result.Lines).SyncedWords, result.PreservedSyncedWords);
            Assert.Equal(LyricsTiming.Count(lines).SyncedWords, result.PreservedSyncedWords + result.LostSyncedWords);
            Assert.Equal(
                LyricsParser.ToText(lines) == LyricsParser.ToText(editedLines)
                    && lines.Select(l => l.StartsStanza).SequenceEqual(editedLines.Select(l => l.StartsStanza)),
                result.IsUnchanged);

            if (result.IsUnchanged)
                Assert.Equal(0, result.LostSyncedWords);
        }
    }

    // Sincroniza al azar, dejando a veces huecos y palabras sin marcar.
    private static void SyncRandomly(Random random, List<LyricLine> lines, TimingOptions options)
    {
        var time = 500;
        foreach (var _ in lines.SelectMany(l => l.Words))
        {
            time += random.Next(60, 900);
            LyricsTiming.Mark(lines, time, options);
        }

        if (random.Next(2) == 0)
            LyricsTiming.ClearWord(lines, RandomWord(random, lines), options);
        if (random.Next(3) == 0)
            LyricsTiming.ClearFrom(lines, RandomWord(random, lines), options);
    }

    // Ediciones típicas: borrar, insertar, cambiar o dividir palabras, cambiar letras, mover o unir frases.
    private static List<LyricLine> Edit(Random random, List<LyricLine> lines)
    {
        var words = lines.Select(l => l.Words.Select(w => w.Text).ToList()).ToList();
        var stanzas = lines.Select(l => l.StartsStanza).ToList();
        var edits = random.Next(0, 5);

        for (var e = 0; e < edits && words.Count > 0; e++)
        {
            var line = random.Next(words.Count);
            switch (random.Next(8))
            {
                case 0 when words[line].Count > 1:
                    words[line].RemoveAt(random.Next(words[line].Count));
                    break;
                case 1:
                    words[line].Insert(random.Next(words[line].Count + 1), Vocabulary[random.Next(Vocabulary.Length)]);
                    break;
                case 2:
                    words[line][random.Next(words[line].Count)] = Vocabulary[random.Next(Vocabulary.Length)];
                    break;
                case 3:
                {
                    var index = random.Next(words[line].Count);
                    var text = words[line][index];
                    words[line][index] = text.Length > 2 ? text.Remove(random.Next(text.Length), 1) : text + "x";
                    break;
                }

                case 4 when words.Count > 1:
                    words.RemoveAt(line);
                    stanzas.RemoveAt(line);
                    break;
                case 5 when words.Count > 1:
                {
                    var other = random.Next(words.Count);
                    (words[line], words[other]) = (words[other], words[line]);
                    break;
                }

                case 6 when line + 1 < words.Count:
                    words[line].AddRange(words[line + 1]);
                    words.RemoveAt(line + 1);
                    stanzas.RemoveAt(line + 1);
                    break;
                case 7 when words[line].Count > 1:
                {
                    var cut = random.Next(1, words[line].Count);
                    words.Insert(line + 1, words[line].GetRange(cut, words[line].Count - cut));
                    stanzas.Insert(line + 1, false);
                    words[line].RemoveRange(cut, words[line].Count - cut);
                    break;
                }
            }
        }

        if (stanzas.Count > 0)
            stanzas[0] = true;

        // Se pasa por el analizador de letras para que el resultado sea el que daría el texto editado.
        var parsed = new List<LyricLine>();
        for (var l = 0; l < words.Count; l++)
        {
            var text = string.Join(' ', words[l]);
            var line = LyricsParser.Parse(text);
            Assert.Single(line);
            line[0].StartsStanza = stanzas[l];
            parsed.Add(line[0]);
        }

        return parsed;
    }
}
