using FurSing.Core.Transcription;
using static FurSing.Core.Tests.Transcription.TranscriptionTestKit;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Reglas de lectura del JSON de whisper.cpp con tokens sintéticos.</summary>
public sealed class WhisperJsonTests
{
    private static string Dump(TranscriptionResult result)
        => string.Join(' ', Words(result).Select(w => $"{w.Text}@{w.StartMs}-{w.EndMs}"));

    [Fact]
    public void SpecialTokensAreSkippedAndDoNotMoveTheTimes()
    {
        var result = Parse(Seg(
            Tok(" Hola", 0, 300, 30), Tok("[_TT_400]", 300, 300, 40), Tok("<|es|>", 300, 300), Tok(" mundo", 300, 900, 80)));

        Assert.Equal("Hola@0-300 mundo@300-800", Dump(result));
    }

    [Fact]
    public void LanguageComesFromTheResult()
    {
        Assert.Equal("es", WhisperJson.Parse(Doc("es", Seg(Tok(" Hola", 0, 300, 30)))).Language);
    }

    [Fact]
    public void ATokenWithoutLeadingSpaceContinuesTheWord()
    {
        var result = Parse(Seg(Tok(" man", 0, 100, 20), Tok("z", 100, 200, 40), Tok("anas", 200, 700, 70), Tok(" rojas", 700, 900, 90)));

        Assert.Equal(["manzanas", "rojas"], Words(result).Select(w => w.Text));
        Assert.Equal(700, Words(result)[0].EndMs);
        Assert.Equal(700, Words(result)[1].StartMs);
    }

    [Fact]
    public void ThePunctuationJoinsThePreviousWordAndExtendsItsEnd()
    {
        var result = Parse(Seg(Tok(" Hola", 0, 400, 40), Tok(",", 400, 500, 50), Tok(" mundo", 500, 1000, 100), Tok(".", 1000, 1100, 110)));

        Assert.Equal("Hola,@0-500 mundo.@500-1100", Dump(result));
    }

    [Fact]
    public void APunctuationTokenBeforeAnyWordOfTheSegmentIsDropped()
    {
        var result = Parse(Seg(Tok(" ¿", 0, 50, 5), Tok(" Cómo", 50, 400, 40), Tok("?", 400, 450, 45)));

        Assert.Equal(["Cómo?"], Words(result).Select(w => w.Text));
        Assert.Equal(450, Words(result)[0].EndMs);
    }

    [Fact]
    public void SpanishOpeningMarkAfterASpaceStartsTheNextWord()
    {
        var result = Parse(Seg(
            Tok(" Hola", 0, 300, 30), Tok(".", 300, 350, 35), Tok(" ¿", 400, 450, 45), Tok("Qu", 450, 600, 60), Tok("é", 600, 700, 70), Tok("?", 700, 750, 75)));

        Assert.Equal(["Hola.", "¿Qué?"], Words(result).Select(w => w.Text));
        Assert.Equal(350, Words(result)[1].StartMs); // La regla de inicio con DTW no cambia: el fin de la palabra anterior.
    }

    [Theory]
    [InlineData("¡", "¡Fuego!", "!")]
    [InlineData("(", "(now)", ")")]
    [InlineData("\"", "\"now\"", "\"")]
    [InlineData("«", "«now»", "»")]
    public void OpeningMarksAfterASpaceBelongToTheFollowingWord(string open, string expected, string close)
    {
        var body = open == "¡" ? "Fuego" : "now";
        var result = Parse(Seg(Tok(" See", 0, 300, 30), Tok(" " + open, 300, 350, 35), Tok(body, 350, 700, 70), Tok(close, 700, 750, 75)));

        Assert.Equal(["See", expected], Words(result).Select(w => w.Text));
    }

    [Fact]
    public void ASeparatingDashBetweenSpacedWordsJoinsThePreviousWord()
    {
        var result = Parse(Seg(Tok(" uno", 0, 300, 30), Tok(" -", 300, 350, 35), Tok(" dos", 350, 700, 70)));

        Assert.Equal(["uno-", "dos"], Words(result).Select(w => w.Text));
    }

    [Fact]
    public void ASpacedOpeningMarkAtTheStartOfASegmentStartsItsFirstWordWhenGlued()
    {
        var result = Parse(Seg(Tok(" ¿", 0, 50, 5), Tok("Cómo", 50, 400, 40), Tok("?", 400, 450, 45)));

        Assert.Equal(["¿Cómo?"], Words(result).Select(w => w.Text));
    }

    [Fact]
    public void ThePunctuationOnlyTokenAlsoJoinsWhenItHasALeadingSpace()
    {
        var result = Parse(Seg(Tok(" Hola", 0, 400, 40), Tok(" ...", 400, 500, 50), Tok(" mundo", 500, 900, 90)));

        Assert.Equal(["Hola...", "mundo"], Words(result).Select(w => w.Text));
    }

    [Fact]
    public void TheFirstTokenOfASegmentStartsAWordEvenWithoutLeadingSpace()
    {
        var result = Parse(Seg(Tok("Hola", 0, 400, 40)), Seg(Tok("mundo", 400, 900, 90)));

        Assert.Equal(["Hola", "mundo"], Words(result).Select(w => w.Text));
        Assert.Equal(2, result.Segments.Count);
    }

    [Theory]
    [InlineData(1, 340)]
    [InlineData(3, 520)]
    [InlineData(5, 700)]
    [InlineData(12, 1330)]
    [InlineData(14, 1500)]
    [InlineData(30, 1500)]
    public void AWordAfterALongGapStartsNoEarlierThanItsEndMinusTheLongestPossibleDuration(int letters, int longest)
    {
        // El token anterior acaba en 10 ms y la palabra en 100 s: sin tope se encendería durante todo el hueco.
        var result = Parse(Seg(Tok(" a", 0, 10, 1), Tok(" " + new string('b', letters), 10, 100_000, 10_000)));

        var word = Words(result)[1];
        Assert.Equal(100_000, word.EndMs);
        Assert.Equal(100_000 - longest, word.StartMs);
    }

    [Fact]
    public void ADigitCountsAsALetterForTheLongestDuration()
    {
        var result = Parse(Seg(Tok(" a", 0, 10, 1), Tok(" 1234", 10, 100_000, 10_000)));

        Assert.Equal(100_000 - 610, Words(result)[1].StartMs);
    }

    [Fact]
    public void AWordWithinTheLongestDurationStartsAtTheEndOfThePreviousToken()
    {
        var result = Parse(Seg(Tok(" Hola", 0, 300, 30), Tok(" mundo", 300, 900, 80)));

        Assert.Equal(300, Words(result)[1].StartMs);
    }

    [Theory]
    [InlineData(300, 0)]
    [InlineData(5000, 4390)]
    public void TheFirstWordOfTheFileStartsAtItsEndMinusTheLongestDurationButNotBeforeZero(int dtwMs, int expectedStart)
    {
        var result = Parse(Seg(Tok(" Hola", 0, 100, dtwMs / 10)));

        Assert.Equal(expectedStart, Words(result)[0].StartMs);
        Assert.Equal(dtwMs, Words(result)[0].EndMs);
    }

    [Fact]
    public void AWordStartsAtTheEndOfTheLastTokenOfAnEarlierSegment()
    {
        var result = Parse(Seg(Tok(" Hola", 0, 900, 100)), Seg(Tok(" mundo", 3000, 4000, 150)));

        Assert.Equal(1000, result.Segments[1].Words[0].StartMs);
        Assert.Equal(1500, result.Segments[1].Words[0].EndMs);
    }

    [Fact]
    public void WithoutAnyDtwTimeStartsAndEndsComeFromTheOffsets()
    {
        var result = Parse(Seg(Tok(" Hola", 100, 400), Tok(",", 400, 450), Tok(" mundo", 600, 900)));

        Assert.Equal("Hola,@100-450 mundo@600-900", Dump(result));
    }

    [Fact]
    public void WithoutDtwTheLongestDurationDoesNotApply()
    {
        var result = Parse(Seg(Tok(" Hola", 0, 90_000)));

        Assert.Equal("Hola@0-90000", Dump(result));
    }

    [Fact]
    public void ATokenWithoutDtwInAFileThatHasItFallsBackToTheOffsetEnd()
    {
        var result = Parse(Seg(Tok(" uno", 0, 400, 50), Tok(" dos", 400, 900, -1), Tok(" tres", 900, 1500, 150)));

        Assert.Equal("uno@0-500 dos@500-900 tres@900-1500", Dump(result));
    }

    [Fact]
    public void OutOfOrderDtwTimesStillGiveAnOrderedConsistentResult()
    {
        var result = Parse(Seg(Tok(" uno", 0, 100, 100), Tok(" dos", 100, 200, 50), Tok(" tres", 200, 300, 200)));

        AssertConsistent(result);
        Assert.Equal("uno@480-1000 dos@1000-1050 tres@1390-2000", Dump(result));
    }

    [Fact]
    public void WordsEndingAtTheSameInstantLastAtLeast50MsAndTheEarlierWordIsTheOneShortened()
    {
        var result = Parse(Seg(Tok(" a", 0, 100, 100), Tok(" b", 100, 100, 100), Tok(" c", 100, 100, 100)));

        AssertConsistent(result);
        Assert.Equal("a@660-950 b@950-1000 c@1000-1050", Dump(result));
    }

    [Fact]
    public void WordsAtTheStartOfTheFileThatCannotMoveEarlierArePushedLater()
    {
        var result = Parse(Seg(Tok(" a", 0, 0, 0), Tok(" b", 0, 0, 0), Tok(" c", 0, 0, 0)));

        AssertConsistent(result);
        Assert.Equal([0, 50, 100], Words(result).Select(w => w.StartMs));
    }

    [Fact]
    public void ConfidenceIsTheLowestProbabilityOfTheWordsTokens()
    {
        var result = Parse(Seg(Tok(" man", 0, 100, 20, 0.9), Tok("z", 100, 200, 40, 0.2), Tok("anas", 200, 700, 70, 0.7), Tok(" rojas", 700, 900, 90, 0.95)));

        Assert.Equal(0.2, Words(result)[0].Confidence, 6);
        Assert.Equal(0.95, Words(result)[1].Confidence, 6);
    }

    [Fact]
    public void ASegmentTakesTheTimesOfItsFirstAndLastWordAndSegmentsWithoutWordsAreDropped()
    {
        var result = Parse(
            Seg(Tok(" Hola", 0, 300, 30), Tok(" mundo", 300, 900, 80)),
            Seg(Tok(" ♪", 1000, 1100, 110)),
            Seg(),
            Seg(Tok(" adiós", 2000, 2500, 250)));

        Assert.Equal(2, result.Segments.Count);
        Assert.Equal((0, 800), (result.Segments[0].StartMs, result.Segments[0].EndMs));
        Assert.Equal("adiós", result.Segments[1].Words[0].Text);
        AssertConsistent(result);
    }

    [Fact]
    public void ABomAndWindowsLineEndingsAreAccepted()
    {
        var json = "﻿" + Doc("es", Seg(Tok(" Hola", 0, 300, 30))).Replace("{", "{\r\n\t");

        Assert.Equal(["Hola"], Words(WhisperJson.Parse(json)).Select(w => w.Text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no es json")]
    [InlineData("{\"transcription\": [")]
    [InlineData("[]")]
    [InlineData("5")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"transcription\": 5}")]
    [InlineData("{\"transcription\": [5, \"x\", null, {}, {\"tokens\": 3}, {\"tokens\": [1, \"x\", null, {\"text\": 5}, {\"text\": \"\"}]}]}")]
    public void AMalformedOrUnexpectedFileGivesNoSegmentsAndNeverThrows(string json)
    {
        Assert.Empty(WhisperJson.Parse(json).Segments);
    }

    [Fact]
    public void ATokenWithFieldsOfTheWrongTypeIsReadWithDefaultsAndTheWordIsKept()
    {
        var result = WhisperJson.Parse("{\"transcription\": [{\"tokens\": [{\"text\": \" a\", \"offsets\": \"x\", \"t_dtw\": \"y\", \"p\": \"z\"}]}]}");

        Assert.Equal(["a"], Words(result).Select(w => w.Text));
        AssertConsistent(result);
    }

    [Fact]
    public void AFileWithOnlyTheLanguageKeepsItAndHasNoSegments()
    {
        var result = WhisperJson.Parse("{\"result\":{\"language\":\"es\"}}");

        Assert.Equal("es", result.Language);
        Assert.Empty(result.Segments);
    }
}
