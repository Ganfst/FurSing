using System.Text;
using FurSing.Core.Lyrics.Subtitles;
using static FurSing.Core.Tests.Lyrics.Subtitles.SubtitleTestKit;

namespace FurSing.Core.Tests.Lyrics.Subtitles;

/// <summary>Detección, estrofas, orden, reparto proporcional y robustez del lector.</summary>
public sealed class SubtitleReaderRulesTests
{
    [Theory]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nhi\n", "song.txt", SubtitleFormat.SubRip)]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\nhi\n", null, SubtitleFormat.SubRip)]
    [InlineData("[00:01.00]hi\n", "song.srt", SubtitleFormat.Lrc)]
    [InlineData("[ti:Name]\n", "song.txt", SubtitleFormat.Lrc)]
    [InlineData("[Events]\nDialogue: 0,0:00:01.00,0:00:02.00,,,0,0,0,,hi\n", "song.lrc", SubtitleFormat.SubStation)]
    [InlineData("WEBVTT\n\n00:01.000 --> 00:02.000\nhi\n", "song.srt", SubtitleFormat.WebVtt)]
    [InlineData("00:01.000 --> 00:02.000\nhi\n", "song.vtt", SubtitleFormat.WebVtt)]
    [InlineData("just words\n", "song.srt", SubtitleFormat.SubRip)]
    [InlineData("", "song.ass", SubtitleFormat.SubStation)]
    [InlineData("", "song.ssa", SubtitleFormat.SubStation)]
    [InlineData("", "song.lrc", SubtitleFormat.Lrc)]
    [InlineData("just words\n", "song.xyz", SubtitleFormat.PlainText)]
    public void Detect_UsesContentFirstAndTheExtensionOnlyWhenContentDoesNotDecide(string text, string? fileName, SubtitleFormat expected)
        => Assert.Equal(expected, SubtitleReader.Read(text, fileName).Format);

    [Fact]
    public void Stanzas_StartAtTheFirstLineAfterEmptyCuesAndAfterGapsOfFourSecondsOrMore()
    {
        var text = Srt(
            (1000, 2000, "one a"),
            (2500, 3000, "two b"),
            (7000, 8000, "three c"),
            (11_999, 12_500, "four d"),
            (13_000, 13_500, string.Empty),
            (14_000, 15_000, "five e"));

        var import = SubtitleReader.Read(text);

        Assert.Equal([true, false, true, false, true], import.Lines.Select(l => l.StartsStanza));
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void Cues_AreSortedByStartAndOverlappingOnesStayAsConsecutiveLines()
    {
        var import = SubtitleReader.Read(Srt((3000, 6000, "later words go"), (1000, 4000, "early words here now")));

        Assert.Equal([1000, 3000], import.Lines.Select(l => l.StartMs));
        Assert.Equal("early", import.Lines[0].Words[0].Text);
    }

    [Fact]
    public void Sharing_GivesAOneLetterWordAtLeastFiftyMilliseconds()
    {
        var import = SubtitleReader.Read(Srt((0, 700, "a extraordinarily")));

        Assert.Equal(["a@0-87 extraordinarily@87-700"], Dump(import));
    }

    [Fact]
    public void MalformedCues_AreSkippedAndCounted()
    {
        var text = Srt((1000, 2000, "good one")) + "2\nnot a cue at all\n\n3\n00:00:0x,000 --> 00:00:05,000\nbad time\n\n4\n00:00:06,000 --> 00:00:05,000\nends before it starts\n\n";

        var import = SubtitleReader.Read(text, "a.srt");

        Assert.Single(import.Lines);
        Assert.Equal(3, import.SkippedCues);
    }

    [Fact]
    public void ContentWithoutUsableCues_GivesAnEmptyImport()
    {
        var import = SubtitleReader.Read("\n\n  \n", "a.srt");

        Assert.Empty(import.Lines);
        Assert.Equal(0, import.SkippedCues);
        Assert.Null(import.Title);
    }

    [Fact]
    public void Caps_IgnoreCuesBeyondTwentyThousandAndCountThem()
    {
        var text = new StringBuilder();
        for (var i = 0; i < 20_001; i++)
            text.Append(i + 1).Append("\n00:00:01,000 --> 00:00:02,000\nx\n\n");

        var import = SubtitleReader.Read(text.ToString(), "a.srt");

        Assert.Equal(20_000, import.Lines.Count);
        Assert.Equal(1, import.SkippedCues);
    }

    [Fact]
    public void Caps_TruncateLinesLongerThanTwoThousandCharactersAndCountThem()
    {
        var import = SubtitleReader.Read(new string('a', 5000) + "\nshort");

        Assert.Equal(2000, import.Lines[0].Words[0].Text.Length);
        Assert.Equal("short", import.Lines[1].Words[0].Text);
        Assert.Equal(1, import.SkippedCues);
    }

    [Theory]
    [InlineData("", "00:01.000")]
    [InlineData("WEBVTT\n\n", "00:01.000")]
    [InlineData("[Events]\nFormat: Start, End, Text\n", "0:00:01.00")]
    [InlineData("[00:01.00]", "x")]
    [InlineData("1\n00:00:01,000 --> 00:00:02,000\n", "x")]
    public void GarbageInput_NeverThrows(string prefix, string filler)
    {
        string[] pieces =
        [
            "<", ">", "{", "}", @"\k10", @"\N", "[", "]", "-->", ":", ",", ".", filler, "\n", "\r\n", " ", "a", "é", "&amp;", "&", ";",
            "Dialogue:", "[Events]", "WEBVTT", "9999999999", "♪", "﻿", "<00:01.000>",
        ];
        var random = new Random(14);

        for (var round = 0; round < 150; round++)
        {
            var text = new StringBuilder(prefix);
            for (var i = 0; i < 80; i++)
                text.Append(pieces[random.Next(pieces.Length)]);

            foreach (var name in new[] { null, "a.srt", "a.vtt", "a.ass", "a.lrc", "a.txt" })
            {
                var import = SubtitleReader.Read(text.ToString(), name);
                var lines = SubtitleConverter.ToLyricLines(import, round % 2 == 0 ? 5000 : null, 1500);
                Timing.TimingTestKit.AssertNormalForm(lines, $"ronda {round}, {name}");
            }
        }
    }

    [Fact]
    public void Entities_AreDecodedIncludingTheAmpersand()
    {
        var import = SubtitleReader.Read("1\n00:00:01,000 --> 00:00:02,000\nTom &amp; Jerry &lt;3 &foo;\n");

        Assert.Equal(["Tom &", "Jerry", "<3", "&foo;"], import.Lines[0].Words.Select(w => w.Text));
    }

    [Fact]
    public void PlainText_AndCueText_KeepWhatFollowsUnicodeLineSeparators()
    {
        var plain = SubtitleReader.Read("alpha beta\u2028gamma delta\nepsilon");
        Assert.Equal(["alpha beta", "gamma delta", "epsilon"], plain.Lines.Select(l => string.Join(' ', l.Words.Select(w => w.Text))));

        var cue = SubtitleReader.Read("1\n00:00:01,000 --> 00:00:03,000\nalpha beta\u2028gamma delta\n");
        Assert.Equal(["alpha beta", "gamma delta"], cue.Lines.Select(l => string.Join(' ', l.Words.Select(w => w.Text))));
    }

    [Fact]
    public void SubRip_CuesWithoutBlankLineBetweenThemAreSeparateCues()
    {
        var import = SubtitleReader.Read("1\n00:00:01,000 --> 00:00:02,000\nHello\n2\n00:00:03,000 --> 00:00:04,000\nWorld\n");

        Assert.Equal(0, import.SkippedCues);
        Assert.Equal(["Hello@1000-2000", "World@3000-4000"], Dump(import));
    }

    [Theory]
    [InlineData("[01:02:50]ab cd", 62500)]
    [InlineData("[01:02.50]ab cd", 62500)]
    public void Lrc_ColonBeforeTheFractionMeansHundredthsNotSeconds(string text, int expectedStart)
    {
        var import = SubtitleReader.Read(text);

        Assert.Equal(expectedStart, import.Lines[0].StartMs);
    }

    [Fact]
    public void EnhancedLrc_ColonBeforeTheFractionMeansHundredthsNotSeconds()
    {
        var import = SubtitleReader.Read("[00:01.00]<01:02:50>ab cd");

        Assert.Equal(62500, import.Lines[0].Words[0].StartMs);
    }
}
