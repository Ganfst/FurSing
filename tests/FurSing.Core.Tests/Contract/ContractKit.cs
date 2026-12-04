using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.Core.Tests.Contract;

/// <summary>Utilidades compartidas de las pruebas de caja negra del contrato M3.</summary>
internal static class ContractKit
{
    /// <summary>Palabra sin sincronizar.</summary>
    public static readonly (int? S, int? E) U = (null, null);

    /// <summary>Canción de referencia del contrato: L0, L1 y L2 (esta última abre estrofa).</summary>
    public const string SongText = "Hola mundo cruel\nAdiós luna\n\nVuelve ya";

    /// <summary>Estado final del ejemplo E1.</summary>
    public static readonly (int? S, int? E)[] E1Final =
    [
        (10000, 10400), (10400, 10900), (10900, 12000), (12000, 12500), (12500, 14000), (20000, 20600), (20600, 22100),
    ];

    public static List<LyricLine> Song(params (int? S, int? E)[] times) => Sheet(SongText, times);

    public static List<LyricLine> Sheet(string text, params (int? S, int? E)[] times)
    {
        var lines = LyricsParser.Parse(text);
        Apply(lines, times);
        return lines;
    }

    /// <summary>Asigna tiempos por índice plano; las palabras que sobran quedan sin sincronizar.</summary>
    public static void Apply(IReadOnlyList<LyricLine> lines, (int? S, int? E)[] times)
    {
        var flat = Flat(lines);
        for (var i = 0; i < times.Length; i++)
        {
            flat[i].StartMs = times[i].S;
            flat[i].EndMs = times[i].E;
        }
    }

    public static List<LyricWord> Flat(IReadOnlyList<LyricLine> lines) => lines.SelectMany(l => l.Words).ToList();

    /// <summary>WordRef de la palabra con ese índice plano.</summary>
    public static WordRef Ref(IReadOnlyList<LyricLine> lines, int flat)
    {
        for (var l = 0; l < lines.Count; l++)
        {
            if (flat < lines[l].Words.Count)
                return new WordRef(l, flat);
            flat -= lines[l].Words.Count;
        }

        throw new ArgumentOutOfRangeException(nameof(flat));
    }

    public static TimingOptions Opt(int duration = 60000, int cap = 1500) => new(duration, cap);

    public static MarkResult Mark(IReadOnlyList<LyricLine> lines, int timeMs, TimingOptions? options = null, bool guard = false)
        => LyricsTiming.Mark(lines, timeMs, options ?? Opt(), guard);

    public static LyricsMergeResult Merge(IReadOnlyList<LyricLine> current, string editedText, TimingOptions? options = null,
        int maxCells = LyricsMerge.DefaultMaxAlignmentCells)
        => LyricsMerge.Merge(current, LyricsParser.Parse(editedText), options ?? Opt(), maxCells);

    public static string Fmt(int? value) => value?.ToString() ?? "-";

    public static string Render(IReadOnlyList<LyricLine> lines)
        => string.Join(" | ", lines.Select(l => string.Join(" ", l.Words.Select(w => $"{w.Text}[{Fmt(w.StartMs)}:{Fmt(w.EndMs)}]"))));

    /// <summary>Compara texto y tiempos de todas las palabras (las que no se indican se esperan sin sincronizar).</summary>
    public static void AssertTimes(IReadOnlyList<LyricLine> lines, params (int? S, int? E)[] expected)
    {
        var flat = Flat(lines);
        Assert.True(expected.Length <= flat.Count, $"Se esperaban {expected.Length} palabras pero la hoja tiene {flat.Count}: {Render(lines)}");
        var exp = string.Join(" ", flat.Select((w, i) =>
            i < expected.Length ? $"{w.Text}[{Fmt(expected[i].S)}:{Fmt(expected[i].E)}]" : $"{w.Text}[-:-]"));
        var act = string.Join(" ", flat.Select(w => $"{w.Text}[{Fmt(w.StartMs)}:{Fmt(w.EndMs)}]"));
        Assert.Equal(exp, act);
        NormalForm.AssertHolds(lines);
    }

    public static (string Text, int? Start, int? End)[] Snap(IReadOnlyList<LyricLine> lines)
        => Flat(lines).Select(w => (w.Text, w.StartMs, w.EndMs)).ToArray();

    public static List<LyricLine> Clone(IReadOnlyList<LyricLine> lines) =>
        lines.Select(l => new LyricLine
        {
            StartsStanza = l.StartsStanza,
            Words = l.Words.Select(w => new LyricWord { Text = w.Text, StartMs = w.StartMs, EndMs = w.EndMs }).ToList(),
        }).ToList();

    /// <summary>Comprueba que el resultado de una mezcla tiene exactamente la estructura y los textos del texto editado.</summary>
    public static void AssertStructure(IReadOnlyList<LyricLine> actual, string editedText)
    {
        var expected = LyricsParser.Parse(editedText);
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].StartsStanza, actual[i].StartsStanza);
            Assert.Equal(expected[i].Words.Select(w => w.Text), actual[i].Words.Select(w => w.Text));
        }
    }
}
