using FurSing.Core.Transcription;
using static FurSing.Core.Tests.Transcription.TranscriptionTestKit;

namespace FurSing.Core.Tests.Transcription;

/// <summary>
/// Salida real de whisper.cpp (frases inventadas leídas por una voz sintética, no una canción) comparada con los tiempos
/// verdaderos de las muestras. No dice nada de cómo se comporta con voz cantada.
/// </summary>
public sealed class RealWhisperJsonTests
{
    [Theory]
    [InlineData("es-base-dtw", "es", "es")]
    [InlineData("es-tiny-dtw", "es", "es")]
    [InlineData("en-base-dtw", "en", "en")]
    public void WordStartsAreWithin200MsOfTheTruthInTheMedianForDtwFiles(string file, string truth, string language)
    {
        var result = WhisperJson.Parse(Real(file));

        Assert.Equal(language, result.Language);
        AssertConsistent(result);
        var errors = StartErrors(result, Truth(truth));
        Assert.True(errors.Count >= 50, $"Solo {errors.Count} palabras emparejadas");
        Assert.True(MedianAbsolute(errors) <= 200, $"Mediana {MedianAbsolute(errors)} ms");
    }

    [Fact]
    public void WithTonesBeforeAndAfterTheSpeechNoWordStartsInsideTheFirst14Seconds()
    {
        var result = WhisperJson.Parse(Real("tone-base-dtw"));

        AssertConsistent(result);
        Assert.All(Words(result), word => Assert.True(word.StartMs >= 14_000, $"«{word.Text}» empieza en {word.StartMs} ms"));

        var errors = StartErrors(result, Truth("en-con-tono"));
        Assert.True(errors.Count >= 50);
        Assert.True(MedianAbsolute(errors) <= 200, $"Mediana {MedianAbsolute(errors)} ms");
    }

    [Theory]
    [InlineData("en-tiny-nodtw")]
    [InlineData("tone-tiny-nodtw")]
    public void FilesWithoutDtwStillGiveConsistentWordsFromTheOffsets(string file)
    {
        var result = WhisperJson.Parse(Real(file));

        AssertConsistent(result);
        Assert.True(Words(result).Length >= 60);
    }

    [Fact]
    public void TheSpanishTextKeepsItsAccentsAndTheirPunctuation()
    {
        var text = string.Join(' ', Words(WhisperJson.Parse(Real("es-base-dtw"))).Select(w => w.Text));

        Assert.Contains("río", text);
        Assert.Contains("pequeña", text);
    }

    [Fact]
    public void ACompleteRealFileIsReadWhenTheEngineFolderIsAvailable()
    {
        var root = Environment.GetEnvironmentVariable("FURSING_WHISPER_TEST");
        var path = root is null ? null : Path.Combine(root, "a", "ejemplo.json");
        if (path is null || !File.Exists(path))
            return;

        var result = WhisperJson.Parse(File.ReadAllText(path));

        AssertConsistent(result);
        Assert.Equal(58, Words(result).Length);
        Assert.Equal(Words(WhisperJson.Parse(Real("es-base-dtw"))), Words(result), new WordComparer());
    }

    private sealed class WordComparer : IEqualityComparer<TranscribedWord>
    {
        public bool Equals(TranscribedWord? x, TranscribedWord? y)
            => x is not null && y is not null && x.Text == y.Text && x.StartMs == y.StartMs && x.EndMs == y.EndMs;

        public int GetHashCode(TranscribedWord word) => HashCode.Combine(word.Text, word.StartMs, word.EndMs);
    }
}
