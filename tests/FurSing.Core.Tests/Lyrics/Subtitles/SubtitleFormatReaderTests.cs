using FurSing.Core.Lyrics;
using FurSing.Core.Lyrics.Subtitles;
using static FurSing.Core.Tests.Lyrics.Subtitles.SubtitleTestKit;

namespace FurSing.Core.Tests.Lyrics.Subtitles;

/// <summary>Un lector por formato, con una muestra original de cada uno.</summary>
public sealed class SubtitleFormatReaderTests
{
    [Fact]
    public void SubRip_RemovesTagsAndSharesTheIntervalByLetters()
    {
        var import = SubtitleReader.Read(Srt((1000, 3000, @"<i>Sing</i> to the {\an8}moon")), "a.srt");

        Assert.Equal(SubtitleFormat.SubRip, import.Format);
        Assert.Equal(["Sing@1000-1615 to@1615-1923 the@1923-2384 moon@2384-3000"], Dump(import));
        Assert.Equal((1000, 3000), (import.Lines[0].StartMs, import.Lines[0].EndMs));
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void SubRip_MultiLineCueSharesItsIntervalAmongAllWordsInOrder()
    {
        var import = SubtitleReader.Read(Srt((5000, 7000, "<b>Ab</b> cd\n<font color=\"red\">ef</font>")), "a.srt");

        Assert.Equal(["Ab@5000-5666 cd@5666-6333", "ef@6333-7000"], Dump(import));
        Assert.All(import.Lines, line => Assert.Equal((5000, 7000), (line.StartMs, line.EndMs)));
        Assert.True(import.Lines[0].StartsStanza);
        Assert.False(import.Lines[1].StartsStanza);
    }

    [Fact]
    public void SubRip_AcceptsMissingIndexDotsByteOrderMarkAndWindowsLineEndings()
    {
        var text = "﻿00:00:01.000 --> 00:00:02,000\r\nHi there\r\n\r\n2\r\n00:00:03,000 --> 00:00:04,000\r\nBye\r\n";

        var import = SubtitleReader.Read(text);

        Assert.Equal(SubtitleFormat.SubRip, import.Format);
        Assert.Equal(["Hi@1000-1285 there@1285-2000", "Bye@3000-4000"], Dump(import));
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void WebVtt_SkipsNotesStylesAndReadsIdsSettingsAndInlineTimestamps()
    {
        var text = """
            WEBVTT - sample

            NOTE this block is a comment
            that spans two lines

            STYLE
            ::cue { color: red }

            intro
            00:01.000 --> 00:04.000 align:start position:10%
            <v Ann><c.yellow>La</c> <00:02.000>la <00:03.000>lo</v>

            00:00:05.000 --> 00:00:06.000
            Plain cue
            """;

        var import = SubtitleReader.Read(text, "song.vtt");

        Assert.Equal(SubtitleFormat.WebVtt, import.Format);
        Assert.Equal(["La@1000-2000 la@2000-3000 lo@3000-4000", "Plain@5000-5625 cue@5625-6000"], Dump(import));
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void SubStation_ReadsKaraokeTagsWithExactWordTimes()
    {
        var text = """
            [Script Info]
            Title: Test Song

            [V4+ Styles]
            Format: Name, Fontname
            Style: Default,Arial

            [Events]
            Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
            Dialogue: 0,0:00:10.00,0:00:14.00,Default,,0,0,0,,{\k50}Moon{\k25}light {\kf75}dance {\k50}now\Nsecond, line
            Dialogue: 0,0:00:20.00,0:00:22.00,Default,,0,0,0,,{\K10}a {\ko20}b
            Comment: 0,0:00:30.00,0:00:31.00,Default,,0,0,0,,not a dialogue
            """;

        var import = SubtitleReader.Read(text, "song.ass");

        Assert.Equal(SubtitleFormat.SubStation, import.Format);
        Assert.Equal("Test Song", import.Title);
        Assert.Equal(["Moonlight@10000-10750 dance@10750-11500 now@11500-14000", "second,@- line@-", "a@20000-20100 b@20100-22000"], Dump(import));
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void SubStation_WithoutKaraokeSharesTheIntervalAndUsesTheFormatLine()
    {
        var text = """
            [Events]
            Format: Marked, Start, End, Text
            Dialogue: Marked=0,0:00:01.00,0:00:02.00,{\i1}one, two{\i0}
            """;

        var import = SubtitleReader.Read(text);

        Assert.Equal(["one,@1000-1500 two@1500-2000"], Dump(import));
    }

    [Fact]
    public void Lrc_ReadsMetadataOffsetRepeatedTagsEnhancedWordsAndEmptyLines()
    {
        var text = """
            [ti:Sample Title]
            [ar:Some Artist]
            [al:An Album]
            [offset:500]

            [00:10.00]First line here
            [00:14.50]<00:14.50>En <00:15.00>hanced <00:15.80>words
            [00:20.00][00:30.00]Repeat me

            [00:40.00]New stanza
            [00:44.00]
            """;

        var import = SubtitleReader.Read(text, "song.lrc");

        Assert.Equal(SubtitleFormat.Lrc, import.Format);
        Assert.Equal(("Sample Title", "Some Artist", "An Album"), (import.Title, import.Artist, import.Album));
        Assert.Equal(
            ["First@- line@- here@-", "En@14000-14500 hanced@14500-15300 words@15300-?", "Repeat@- me@-", "Repeat@- me@-", "New@- stanza@-"],
            Dump(import));
        Assert.Equal([9500, 14000, 19500, 29500, 39500], import.Lines.Select(l => l.StartMs));
        Assert.Equal([true, false, false, false, true], import.Lines.Select(l => l.StartsStanza));
        Assert.Equal(43500, import.Lines[4].EndMs);
        Assert.Equal(0, import.SkippedCues);
    }

    [Fact]
    public void Lrc_CountsLinesWithoutATimeTagAsSkipped()
    {
        var import = SubtitleReader.Read("[00:01.00]one\n[Chorus]\nloose text\n[00:03.00]two", "a.lrc");

        Assert.Equal(2, import.Lines.Count);
        Assert.Equal(2, import.SkippedCues);
    }

    [Fact]
    public void PlainText_MatchesTheLyricsParser()
    {
        const string Text = "Hola mundo - cruel\n♪ Adiós luna\n\n\nVuelve ya\n";

        var import = SubtitleReader.Read(Text, "letra.txt");
        var expected = LyricsParser.Parse(Text);

        Assert.Equal(SubtitleFormat.PlainText, import.Format);
        Assert.Equal(expected.Select(l => l.StartsStanza), import.Lines.Select(l => l.StartsStanza));
        Assert.Equal(expected.Select(l => l.Words.Select(w => w.Text)), import.Lines.Select(l => l.Words.Select(w => w.Text)));
        Assert.All(import.Lines.SelectMany(l => l.Words), w => Assert.Null(w.StartMs));
        Assert.All(import.Lines, l => Assert.Null(l.StartMs));
    }
}
