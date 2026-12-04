using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.Core.Tests.Timing;

/// <summary>Letra de referencia y comprobaciones compartidas por las pruebas de sincronización y de fusión.</summary>
internal static class TimingTestKit
{
    public const int Duration = 60_000;

    /// <summary>Marcas de la pasada completa E1, en orden de palabra.</summary>
    public static readonly int[] FullPassMarks = [10000, 10400, 10900, 12000, 12500, 20000, 20600];

    public static TimingOptions Options(int durationMs = Duration, int capMs = 1500) => new(durationMs, capMs);

    /// <summary>Hola mundo cruel / Adiós luna / (estrofa nueva) Vuelve ya.</summary>
    public static List<LyricLine> Song() => LyricsParser.Parse("Hola mundo cruel\nAdiós luna\n\nVuelve ya");

    /// <summary>La letra de referencia con las siete marcas de E1 aceptadas.</summary>
    public static List<LyricLine> SongE1Final(TimingOptions? options = null)
    {
        var lines = Song();
        MarkAll(lines, options ?? Options(), FullPassMarks);
        return lines;
    }

    public static void MarkAll(List<LyricLine> lines, TimingOptions options, params int[] times)
    {
        foreach (var time in times)
            Assert.True(LyricsTiming.Mark(lines, time, options).IsAccepted, $"La marca {time} debía aceptarse.");
    }

    public static LyricWord Word(IReadOnlyList<LyricLine> lines, int line, int word) => lines[line].Words[word];

    public static void AssertWord(IReadOnlyList<LyricLine> lines, int line, int word, int? start, int? end)
    {
        var actual = lines[line].Words[word];
        Assert.Equal((start, end), (actual.StartMs, actual.EndMs));
    }

    public static void AssertUnsynced(IReadOnlyList<LyricLine> lines, int line, int word) => AssertWord(lines, line, word, null, null);

    /// <summary>Representación textual completa de los tiempos, para comparar estados.</summary>
    public static string Snapshot(IReadOnlyList<LyricLine> lines)
        => string.Join("|", lines.Select(l => string.Join(",", l.Words.Select(w => $"{w.Text}:{w.StartMs}-{w.EndMs}"))));

    public static List<LyricLine> Clone(IReadOnlyList<LyricLine> lines) =>
        lines.Select(l => new LyricLine
        {
            StartsStanza = l.StartsStanza,
            Words = l.Words.Select(w => new LyricWord { Text = w.Text, StartMs = w.StartMs, EndMs = w.EndMs }).ToList(),
        }).ToList();

    /// <summary>Comprueba N1, N2 y N3 de la forma normal.</summary>
    public static void AssertNormalForm(IReadOnlyList<LyricLine> lines, string context = "")
    {
        LyricWord? previous = null;
        foreach (var word in lines.SelectMany(l => l.Words))
        {
            Assert.True((word.StartMs is null) == (word.EndMs is null), $"N1 incumplida en '{word.Text}'. {context}");
            if (word.StartMs is not { } start)
                continue;

            var end = word.EndMs!.Value;
            Assert.True(start >= 0, $"N2 (inicio negativo) en '{word.Text}'. {context}");
            Assert.True(end >= start + 50, $"N2 (fin < inicio + 50) en '{word.Text}': {start}-{end}. {context}");
            if (previous is not null)
            {
                Assert.True(start >= previous.StartMs!.Value + 50, $"N3 (inicios) en '{word.Text}'. {context}");
                Assert.True(previous.EndMs!.Value <= start, $"N3 (fin pisa al siguiente) en '{previous.Text}'. {context}");
            }

            previous = word;
        }
    }
}
