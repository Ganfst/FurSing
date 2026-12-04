using FurSing.Core.Languages;

namespace FurSing.Core.Tests.Languages.Detection;

public class LanguageDetectionTests
{
    private static LanguageDetection Of(LanguageDetectionKind kind, double confidence) =>
        new(kind, kind == LanguageDetectionKind.Unknown ? [] : [new LanguageShare("es", 1.0)], confidence);

    [Theory]
    [InlineData(0.40, LanguageSuggestion.Detected)]
    [InlineData(0.39999, LanguageSuggestion.Possible)]
    [InlineData(0.15, LanguageSuggestion.Possible)]
    [InlineData(0.14999, LanguageSuggestion.None)]
    [InlineData(0.0, LanguageSuggestion.None)]
    [InlineData(1.0, LanguageSuggestion.Detected)]
    public void Suggest_MapsThresholds_Inclusive(double confidence, LanguageSuggestion expected)
    {
        Assert.Equal(expected, LanguageDetector.Suggest(Of(LanguageDetectionKind.Single, confidence)));
    }

    [Fact]
    public void Suggest_Unknown_IsNone_EvenWithHighConfidence()
    {
        Assert.Equal(LanguageSuggestion.None, LanguageDetector.Suggest(Of(LanguageDetectionKind.Unknown, 0.9)));
        Assert.Equal(LanguageSuggestion.None, LanguageDetector.Suggest(LanguageDetection.Empty));
    }

    [Fact]
    public void Thresholds_AreTheDocumentedValues()
    {
        Assert.Equal(0.40, LanguageDetector.DetectedConfidence);
        Assert.Equal(0.15, LanguageDetector.PossibleConfidence);
    }

    [Fact]
    public void Empty_HasNoLanguageAndNoPrimaryCode()
    {
        Assert.Equal(LanguageDetectionKind.Unknown, LanguageDetection.Empty.Kind);
        Assert.Empty(LanguageDetection.Empty.Languages);
        Assert.Equal(0, LanguageDetection.Empty.Confidence);
        Assert.Null(LanguageDetection.Empty.PrimaryCode);
    }

    [Fact]
    public void PrimaryCode_IsTheFirstLanguage()
    {
        var d = new LanguageDetection(LanguageDetectionKind.Mixed, [new("pt", 0.6), new("en", 0.4)], 0.8);

        Assert.Equal("pt", d.PrimaryCode);
    }
}
