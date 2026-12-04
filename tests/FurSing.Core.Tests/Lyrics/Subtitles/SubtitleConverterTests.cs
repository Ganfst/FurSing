using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Tests.Timing;
using static FurSing.Core.Tests.Lyrics.Subtitles.SubtitleTestKit;

namespace FurSing.Core.Tests.Lyrics.Subtitles;

/// <summary>Conversión de lo importado en frases del proyecto.</summary>
public sealed class SubtitleConverterTests
{
    private const int Cap = 1500;

    private static List<LyricLine> Convert(string text, int? audioMs = null, string? fileName = null)
        => SubtitleConverter.ToLyricLines(SubtitleReader.Read(text, fileName), audioMs, Cap);

    [Fact]
    public void Lrc_EachLineEndsWhereTheNextBeginsAndTheLastAtTheCapOrTheAudioEnd()
    {
        const string Text = "[00:01.00]one two\n[00:05.00]three";

        var open = Convert(Text);
        var bounded = Convert(Text, 5600);

        TimingTestKit.AssertWord(open, 0, 0, 1000, 3000);
        TimingTestKit.AssertWord(open, 0, 1, 3000, 5000);
        TimingTestKit.AssertWord(open, 1, 0, 5000, 6500);
        TimingTestKit.AssertWord(bounded, 1, 0, 5000, 5600);
        TimingTestKit.AssertNormalForm(open);
        TimingTestKit.AssertNormalForm(bounded);
    }

    [Fact]
    public void EnhancedLrc_LastWordEndsAtThePhraseEndCap()
    {
        var lines = Convert("[00:01.00]<00:01.00>ab <00:02.00>cd");

        TimingTestKit.AssertWord(lines, 0, 0, 1000, 2000);
        TimingTestKit.AssertWord(lines, 0, 1, 2000, 3500);
    }

    [Fact]
    public void Lrc_PlainLineAfterAnEmptyTagEndsAtThatTag()
    {
        var lines = Convert("[00:01.00]solo\n[00:03.00]\n[00:30.00]next");

        TimingTestKit.AssertWord(lines, 0, 0, 1000, 3000);
        Assert.True(lines[1].StartsStanza);
    }

    [Fact]
    public void OverlappingAndOutOfOrderCues_EndInNormalForm()
    {
        var lines = Convert(Srt((3000, 6000, "later words go"), (1000, 4000, "early words here now"), (3500, 3600, "a b")));

        Assert.Equal(3, lines.Count);
        Assert.Equal("early", lines[0].Words[0].Text);
        TimingTestKit.AssertNormalForm(lines);
    }

    [Fact]
    public void TimesBeyondTheAudio_LeaveWordsUnsyncedInsteadOfDroppingThem()
    {
        var lines = Convert(Srt((9000, 12_000, "two words"), (50_000, 52_000, "late bloomer")), 10_000);

        TimingTestKit.AssertWord(lines, 0, 0, 9000, 10_000);
        TimingTestKit.AssertUnsynced(lines, 0, 1);
        TimingTestKit.AssertUnsynced(lines, 1, 0);
        TimingTestKit.AssertUnsynced(lines, 1, 1);
        Assert.Equal(4, lines.Sum(l => l.Words.Count));
        TimingTestKit.AssertNormalForm(lines);
    }

    [Fact]
    public void PlainText_ConvertsToUnsyncedLinesWithStanzas()
    {
        var lines = Convert("one two\n\nthree");

        Assert.Equal([true, true], lines.Select(l => l.StartsStanza));
        Assert.All(lines.SelectMany(l => l.Words), w => Assert.Null(w.StartMs));
    }

    [Fact]
    public void RoundTrip_ImportProjectSaveLoadKeepsWordsAndTimes()
    {
        var lines = Convert(Srt((1000, 3000, "<i>Sing</i> to the moon"), (8000, 9000, "and\nback again")), 60_000);
        var project = new KaraokeProject { Lines = lines };

        var loaded = ProjectFile.Deserialize(ProjectFile.Serialize(project));

        Assert.Equal(TimingTestKit.Snapshot(lines), TimingTestKit.Snapshot(loaded.Lines));
        Assert.Equal(lines.Select(l => l.StartsStanza), loaded.Lines.Select(l => l.StartsStanza));
        TimingTestKit.AssertNormalForm(loaded.Lines);
    }

    [Fact]
    public void Lrc_LastLineWithoutEndIsSharedUpToTheAudioEnd()
    {
        var lines = SubtitleConverter.ToLyricLines(SubtitleReader.Read("[00:09.00]one two"), 10_000, 3000);

        Assert.All(lines[0].Words, w =>
        {
            Assert.InRange(w.StartMs!.Value, 9000, 10_000);
            Assert.InRange(w.EndMs!.Value, 9000, 10_000);
        });
    }

    [Fact]
    public void EnhancedLrc_LastWordDoesNotRunPastTheAudio()
    {
        var lines = SubtitleConverter.ToLyricLines(SubtitleReader.Read("[00:09.00]<00:09.00>one <00:09.50>two"), 10_000, 3000);

        Assert.Equal(9500, lines[0].Words[1].StartMs);
        Assert.Equal(10_000, lines[0].Words[1].EndMs);
    }
}
