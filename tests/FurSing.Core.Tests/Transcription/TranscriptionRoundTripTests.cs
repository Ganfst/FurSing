using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Tests.Timing;
using FurSing.Core.Transcription;
using static FurSing.Core.Tests.Transcription.TranscriptionTestKit;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Del JSON del programa al proyecto guardado y vuelto a leer.</summary>
public sealed class TranscriptionRoundTripTests
{
    private const int Cap = 1500;

    [Theory]
    [InlineData("es-base-dtw")]
    [InlineData("en-base-dtw")]
    [InlineData("tone-base-dtw")]
    [InlineData("en-tiny-nodtw")]
    public void TheJsonBecomesLinesAProjectAndComesBackUnchanged(string file)
    {
        var result = WhisperJson.Parse(Real(file));
        var import = TranscriptLines.Build(result);

        var lines = SubtitleConverter.ToLyricLines(import, null, Cap);

        Assert.NotEmpty(lines);
        TimingTestKit.AssertNormalForm(lines);
        Assert.Equal(Words(result).Select(w => w.Text), lines.SelectMany(l => l.Words).Select(w => w.Text));

        // Normalize solo puede acortar el fin de la última palabra de una frase; los inicios se conservan.
        Assert.Equal(
            Words(result).Select(w => w.StartMs),
            lines.SelectMany(l => l.Words).Select(w => w.StartMs!.Value));

        var project = new KaraokeProject { Lines = lines };
        var loaded = ProjectFile.Deserialize(ProjectFile.Serialize(project));

        Assert.Equal(Describe(lines), Describe(loaded.Lines));
    }

    [Fact]
    public void TheRealSpanishClipBecomesSensibleLines()
    {
        var import = TranscriptLines.Build(WhisperJson.Parse(Real("es-base-dtw")));

        Assert.Equal(SubtitleFormat.Transcription, import.Format);
        Assert.True(import.Lines.Count >= 4);
        Assert.All(import.Lines, line =>
        {
            Assert.InRange(line.Words.Count, 1, 8);
            Assert.True(string.Join(' ', line.Words.Select(w => w.Text)).Length <= 42);
        });
        Assert.True(import.Lines[0].StartsStanza);
    }

    private static string[] Describe(IEnumerable<LyricLine> lines)
        => lines.Select(l => $"{l.StartsStanza}|" + string.Join(' ', l.Words.Select(w => $"{w.Text}@{w.StartMs}-{w.EndMs}"))).ToArray();
}
