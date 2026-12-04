using System.Diagnostics;
using System.Globalization;
using System.Text;
using FurSing.Core.Languages;

namespace FurSing.Core.Tests.Languages.Detection;

/// <summary>Pruebas de regresión sobre los corpus escritos para el detector; los umbrales están algo por debajo de lo medido.</summary>
public class LanguageDetectorCorpusTests
{
    private static readonly string[] DetectableCodes =
        ["es", "en", "pt", "fr", "it", "de", "ja", "ko", "zh", "ru", "uk", "ar", "he", "el", "th", "hi"];

    private static readonly string[] NonLatinCodes = ["ja", "ko", "zh", "ru", "ar", "he", "el", "th", "hi"];

    private static double Accuracy(IEnumerable<CorpusLoader.CorpusLine> lines, Func<string, string> transform)
    {
        int n = 0, ok = 0;
        foreach (var l in lines)
        {
            n++;
            if (LanguageDetector.Detect(transform(l.Text)).PrimaryCode == l.Code) ok++;
        }
        return (double)ok / n;
    }

    private static bool SameSet(LanguageDetection d, string[] expected) =>
        d.Languages.Select(x => x.Code).Order().SequenceEqual(expected.Order());

    private static string StripAccents(string text)
    {
        var sb = new StringBuilder();
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        }
        return sb.ToString().Replace("¿", "").Replace("¡", "");
    }

    [Fact]
    public void Lines_A_Top1_AtLeast97Percent_AndEveryLatinLanguageAtLeast93()
    {
        var lines = CorpusLoader.Lines("a-lines.txt");

        Assert.True(Accuracy(lines, t => t) >= 0.97);
        foreach (var code in CorpusLoader.LatinCodes)
            Assert.True(Accuracy(lines.Where(l => l.Code == code), t => t) >= 0.93, code);
    }

    [Fact]
    public void Lines_NonLatin_AllCorrect()
    {
        var lines = CorpusLoader.Lines("a-lines.txt").Concat(CorpusLoader.Lines("b-lines.txt"))
            .Where(l => NonLatinCodes.Contains(l.Code)).ToList();

        Assert.NotEmpty(lines);
        Assert.Equal(1.0, Accuracy(lines, t => t));
    }

    [Fact]
    public void Lines_B_Top1_AtLeast96Percent()
    {
        Assert.True(Accuracy(CorpusLoader.Lines("b-lines.txt"), t => t) >= 0.96);
    }

    [Fact]
    public void Lines_WithConfidenceAtLeastDetected_AreNeverWrong()
    {
        var wrong = new List<string>();
        foreach (var l in CorpusLoader.Lines("a-lines.txt").Concat(CorpusLoader.Lines("b-lines.txt")))
        {
            var d = LanguageDetector.Detect(l.Text);
            if (d.Confidence >= LanguageDetector.DetectedConfidence && d.PrimaryCode != l.Code) wrong.Add(l.Text);
        }

        Assert.Empty(wrong);
    }

    [Fact]
    public void Songs_A_ExactSet_All50()
    {
        var songs = CorpusLoader.Songs("a-lines.txt", "a-songs.txt");

        Assert.Equal(50, songs.Count);
        var failed = songs.Where(s => !SameSet(LanguageDetector.Detect(s.Lines), s.Expected)).Select(s => s.Id).ToList();
        Assert.Empty(failed);
    }

    [Fact]
    public void Songs_B_ExactSet_All24()
    {
        var songs = CorpusLoader.Songs("b-lines.txt", "b-songs.txt");

        Assert.Equal(24, songs.Count);
        var failed = songs.Where(s => !SameSet(LanguageDetector.Detect(s.Lines), s.Expected)).Select(s => s.Id).ToList();
        Assert.Empty(failed);
    }

    [Fact]
    public void Lines_OutOfSet_AtLeast90PercentUnknown()
    {
        var lines = CorpusLoader.Lines("c-lines.txt");

        int unknown = lines.Count(l => LanguageDetector.Detect(l.Text).Kind == LanguageDetectionKind.Unknown);

        Assert.True(unknown >= 32, $"{unknown} de {lines.Count}");
    }

    [Fact]
    public void Songs_OutOfSet_AtMostOneWrong()
    {
        var songs = CorpusLoader.Lines("c-lines.txt").GroupBy(l => l.Code)
            .Select(g => g.Select(x => x.Text).ToList()).ToList();

        int wrong = songs.Count(s => LanguageDetector.Detect(s).Kind != LanguageDetectionKind.Unknown);

        Assert.Equal(7, songs.Count);
        Assert.True(wrong <= 1, $"{wrong} de {songs.Count}");
    }

    [Fact]
    public void Lines_NoAccents_AtLeast96Percent()
    {
        var lines = CorpusLoader.Lines("a-lines.txt").Concat(CorpusLoader.Lines("b-lines.txt"))
            .Where(l => CorpusLoader.LatinCodes.Contains(l.Code));

        Assert.True(Accuracy(lines, StripAccents) >= 0.96);
    }

    [Fact]
    public void EveryCodeReturned_OverAllCorpora_BelongsToTheDetectableSet()
    {
        var returned = new HashSet<string>();
        var all = new[] { "a-lines.txt", "b-lines.txt", "c-lines.txt" }.SelectMany(CorpusLoader.Lines).ToList();
        foreach (var l in all)
            foreach (var s in LanguageDetector.Detect(l.Text).Languages) returned.Add(s.Code);
        foreach (var s in CorpusLoader.Songs("a-lines.txt", "a-songs.txt").Concat(CorpusLoader.Songs("b-lines.txt", "b-songs.txt")))
            foreach (var share in LanguageDetector.Detect(s.Lines).Languages) returned.Add(share.Code);
        foreach (var h in CorpusLoader.HardLines())
            foreach (var s in LanguageDetector.Detect(h.Text).Languages) returned.Add(s.Code);

        Assert.NotEmpty(returned);
        Assert.Empty(returned.Except(DetectableCodes));
    }

    [Fact]
    public void HardLines_AlwaysGiveAWellFormedResult_WhateverTheIntendedBehaviour()
    {
        // El corpus de casos difíciles (espanglish, romanizaciones, jerga) lleva el comportamiento deseado pero el detector no lo garantiza;
        // solo se exige lo que sí promete: nunca falla y siempre devuelve un resultado coherente.
        var hard = CorpusLoader.HardLines();

        Assert.True(hard.Count >= 40);
        foreach (var h in hard)
        {
            var d = LanguageDetector.Detect(h.Text);
            Assert.InRange(d.Confidence, 0.0, 1.0);
            Assert.Equal(d.Kind == LanguageDetectionKind.Unknown, d.Languages.Count == 0);
            if (d.Languages.Count > 0) Assert.Equal(1.0, d.Languages.Sum(x => x.Share), 1e-9);
        }
    }

    [Fact]
    public void Performance_WarmSong_IsFast()
    {
        var song = CorpusLoader.Lines("a-lines.txt").Where(l => l.Code == "es").Select(l => l.Text)
            .Concat(CorpusLoader.Lines("a-lines.txt").Where(l => l.Code == "en").Select(l => l.Text))
            .ToList();
        var text = string.Join('\n', song);
        LanguageDetector.Detect(text);

        // Se toma la mejor de varias tandas: con el equipo ocupado (otras pruebas en paralelo) una
        // tanda suelta puede tardar mucho más sin que el detector se haya vuelto lento.
        var best = double.MaxValue;
        for (int batch = 0; batch < 8; batch++)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) LanguageDetector.Detect(text);
            sw.Stop();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds / 10);
        }

        // Holgado a propósito: solo atrapa un coste que se dispare, no mide.
        Assert.True(best < 20, $"La mejor tanda tardó {best:0.00} ms por llamada.");
    }
}
