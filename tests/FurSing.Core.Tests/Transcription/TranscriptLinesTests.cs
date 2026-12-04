using FurSing.Core.Lyrics.Subtitles;
using FurSing.Core.Transcription;
using static FurSing.Core.Tests.Transcription.TranscriptionTestKit;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Cómo se cortan en frases las palabras reconocidas.</summary>
public sealed class TranscriptLinesTests
{
    private static TranscribedWord W(string text, int start, int end) => new(text, start, end, 0.9);

    private static TranscribedSegment Part(params TranscribedWord[] words) => new(words[0].StartMs, words[^1].EndMs, words);

    private static SubtitleImport Build(params TranscribedSegment[] segments) => TranscriptLines.Build(new TranscriptionResult("es", segments));

    /// <summary>Palabras de duración 100 ms cada 150 ms desde <paramref name="start"/>.</summary>
    private static TranscribedSegment Run(int start, params string[] texts)
        => Part(texts.Select((text, i) => W(text, start + i * 150, start + i * 150 + 100)).ToArray());

    private static string[] Texts(SubtitleImport import) => import.Lines.Select(l => string.Join(' ', l.Words.Select(w => w.Text))).ToArray();

    [Fact]
    public void TheImportCarriesTheTranscriptionFormatAndNoMetadata()
    {
        var import = Build(Run(0, "uno", "dos"));

        Assert.Equal(SubtitleFormat.Transcription, import.Format);
        Assert.Equal(0, import.SkippedCues);
        Assert.Null(import.Title);
        Assert.Null(import.Artist);
        Assert.Null(import.Album);
    }

    [Fact]
    public void WordTimesAreKeptExactlyAndTheLineTakesTheFirstAndLast()
    {
        var import = Build(Part(W("uno", 1234, 1500), W("dos", 1600, 2001)));

        var line = Assert.Single(import.Lines);
        Assert.Equal([(1234, 1500), (1600, 2001)], line.Words.Select(w => (w.StartMs!.Value, w.EndMs!.Value)));
        Assert.Equal((1234, 2001), (line.StartMs, line.EndMs));
    }

    [Fact]
    public void NoResultGivesNoLines() => Assert.Empty(TranscriptLines.Build(TranscriptionResult.Empty).Lines);

    [Fact]
    public void ASegmentBoundaryAlwaysEndsALine()
        => Assert.Equal(["uno dos", "tres cuatro"], Texts(Build(Run(0, "uno", "dos"), Run(400, "tres", "cuatro"))));

    [Theory]
    [InlineData(699, false)]
    [InlineData(700, true)]
    public void ASilenceOf700MsOrMoreStartsANewLine(int gap, bool breaks)
    {
        var import = Build(Part(W("uno", 0, 100), W("dos", 100 + gap, 300 + gap)));

        Assert.Equal(breaks ? 2 : 1, import.Lines.Count);
    }

    [Theory]
    [InlineData("fin.")]
    [InlineData("¿qué?")]
    [InlineData("¡no!")]
    [InlineData("y…")]
    [InlineData("fin。")]
    [InlineData("fin！")]
    [InlineData("dijo.\"")]
    [InlineData("dijo.»")]
    public void AWordThatEndsASentenceEndsTheLine(string ending)
        => Assert.Equal([ending, "luego sigue"], Texts(Build(Part(W(ending, 0, 100), W("luego", 150, 250), W("sigue", 300, 400)))));

    [Theory]
    [InlineData("uno,")]
    [InlineData("uno;")]
    [InlineData("uno")]
    public void CommasAndSemicolonsDoNotEndALine(string first)
        => Assert.Single(Build(Part(W(first, 0, 100), W("dos", 150, 250))).Lines);

    [Fact]
    public void ALineNeverPassesEightWords()
    {
        var import = Build(Run(0, "a", "b", "c", "d", "e", "f", "g", "h", "i"));

        Assert.Equal(["a b c d e f g h", "i"], Texts(import));
    }

    [Fact]
    public void ALineNeverPasses42Characters()
    {
        // Cuatro palabras de 9 letras ocupan 39 caracteres; la quinta llevaría la frase a 49.
        var import = Build(Run(0, "aaaaaaaaa", "bbbbbbbbb", "ccccccccc", "ddddddddd", "eeeeeeeee"));

        Assert.Equal(["aaaaaaaaa bbbbbbbbb ccccccccc ddddddddd", "eeeeeeeee"], Texts(import));
    }

    [Fact]
    public void ALineOfExactly42CharactersIsKept()
    {
        var import = Build(Run(0, "aaaaaaaaa", "bbbbbbbbb", "ccccccccc", "ddddddddd", "ee"));

        Assert.Equal(["aaaaaaaaa bbbbbbbbb ccccccccc ddddddddd ee"], Texts(import));
        Assert.Equal(42, Texts(import)[0].Length);
    }

    [Fact]
    public void WhenALineIsTooLongItBreaksAfterTheLatestCommaThatLeavesTwoWordsOnEachSide()
    {
        var import = Build(Run(0, "a1", "b2,", "c3", "d4,", "e5", "f6", "g7", "h8", "i9"));

        // d4, deja 4 palabras a la izquierda y 5 a la derecha (con i9): es la última coma válida.
        Assert.Equal(["a1 b2, c3 d4,", "e5 f6 g7 h8 i9"], Texts(import));
    }

    [Fact]
    public void ACommaWithOneWordOnASideIsNotUsed()
    {
        // La coma tras «a1» deja una palabra a la izquierda y la de «h8,» una sola a la derecha (la que entra).
        var import = Build(Run(0, "a1,", "b2", "c3", "d4", "e5", "f6", "g7", "h8,", "i9"));

        Assert.Equal(["a1, b2 c3 d4 e5 f6 g7 h8,", "i9"], Texts(import));
    }

    [Fact]
    public void AFullWidthCommaCountsAsAComma()
    {
        var import = Build(Run(0, "a1", "b2，", "c3", "d4", "e5", "f6", "g7", "h8", "i9"));

        Assert.Equal(["a1 b2，", "c3 d4 e5 f6 g7 h8 i9"], Texts(import));
    }

    [Theory]
    [InlineData("Music]")]
    [InlineData("música)")]
    [InlineData("applause*")]
    [InlineData("[Music]")]
    [InlineData("(música)")]
    [InlineData("*applause*")]
    [InlineData("[BLANK_AUDIO]")]
    [InlineData("♪")]
    [InlineData("♪♪")]
    public void SegmentsThatAreNotLyricsAreDropped(string remark)
        => Assert.Equal(["uno dos"], Texts(Build(Part(W(remark, 0, 100)), Run(500, "uno", "dos"))));

    [Fact]
    public void ARemarkMadeOfSeveralWordsIsDropped()
    {
        var import = Build(Part(W("(música", 0, 100), W("de", 150, 250), W("fondo)", 300, 400)), Run(1000, "hola"));

        Assert.Equal(["hola"], Texts(import));
    }

    [Fact]
    public void ARemarkInsideRealLyricsIsKept()
        => Assert.Equal(["hola (eco)"], Texts(Build(Part(W("hola", 0, 100), W("(eco)", 150, 250)))));

    [Fact]
    public void ARemarkThroughTheRealParserNeverReachesTheLines()
    {
        var json = Doc(
            "en",
            Seg(Tok(" [", 0, 50, 5), Tok("Music", 50, 400, 40), Tok("]", 400, 450, 45)),
            Seg(Tok(" ♪", 500, 600, 60), Tok(" ♪", 600, 700, 70)),
            Seg(Tok(" Hello", 1000, 1500, 150), Tok(" there", 1500, 2000, 200)));

        Assert.Equal(["Hello there"], Texts(TranscriptLines.Build(WhisperJson.Parse(json))));
    }

    [Fact]
    public void TextWithoutSpacesIsSplitAtPunctuationAndTheTimeIsSharedByLetters()
    {
        var import = Build(Part(W("你好，世界。再见", 1000, 4000)));

        Assert.Equal(["你好 世界", "再见"], Texts(import));
        Assert.Equal(
            [(1000, 2000), (2000, 3000), (3000, 4000)],
            import.Lines.SelectMany(l => l.Words).Select(w => (w.StartMs!.Value, w.EndMs!.Value)));
    }

    [Theory]
    [InlineData("こんにちは、世界")]
    [InlineData("สวัสดีครับ")]
    public void JapaneseAndThaiWithoutSpacesStayInOneLineWhenThereIsNoSentenceEnd(string text)
        => Assert.Single(Build(Part(W(text, 0, 2000))).Lines);

    [Fact]
    public void ALatinSegmentOfOneWordIsNotSplit()
        => Assert.Equal(["hola,mundo"], Texts(Build(Part(W("hola,mundo", 0, 1000)))));

    [Fact]
    public void TheFirstLineStartsAStanza()
        => Assert.True(Build(Run(0, "uno")).Lines[0].StartsStanza);

    [Theory]
    [InlineData(3999, false)]
    [InlineData(4000, true)]
    public void ASilenceOf4SecondsOrMoreStartsANewStanza(int gap, bool stanza)
    {
        var import = Build(Part(W("uno", 0, 1000)), Part(W("dos", 1000 + gap, 2000 + gap)));

        Assert.Equal([true, stanza], import.Lines.Select(l => l.StartsStanza));
    }

    [Fact]
    public void AStanzaCanStartInTheMiddleOfASegment()
    {
        var import = Build(Part(W("uno", 0, 1000), W("dos", 5000, 5500)));

        Assert.Equal([true, true], import.Lines.Select(l => l.StartsStanza));
    }

    [Fact]
    public void ASentenceBreakWithoutSilenceDoesNotStartAStanza()
    {
        var import = Build(Part(W("uno.", 0, 1000), W("dos", 1100, 1500)));

        Assert.Equal([true, false], import.Lines.Select(l => l.StartsStanza));
    }

    [Fact]
    public void TheStanzaGapIsTheOneOfTheSubtitleImport() => Assert.Equal(4000, SubtitleReader.StanzaGapMs);
}
