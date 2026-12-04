using System.Text.RegularExpressions;
using FurSing.Core.Transcription;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Forma de los datos de los modelos y del paquete del programa.</summary>
public sealed partial class WhisperModelsTests
{
    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Shape();

    [Fact]
    public void ThereIsOneModelPerQualityLevelInOrder()
        => Assert.Equal([TranscriptionQuality.Fast, TranscriptionQuality.Medium, TranscriptionQuality.Faithful], WhisperModels.All.Select(m => m.Quality));

    [Fact]
    public void EveryModelHasPlausibleData()
    {
        foreach (var model in WhisperModels.All)
        {
            Assert.True(model.Bytes > 0, model.FileName);
            Assert.Matches(Sha256Shape(), model.Sha256);
            Assert.Equal("huggingface.co", new Uri(model.Url).Host);
            Assert.Equal("https", new Uri(model.Url).Scheme);
            Assert.EndsWith("/" + model.FileName, model.Url);
            Assert.False(string.IsNullOrWhiteSpace(model.DtwPreset));
            Assert.Equal(model.FileName, Path.GetFileName(model.FileName));
            Assert.All(model.FileName, ch => Assert.True(ch < 128, "El nombre debe ser ASCII: el programa falla con otros."));
        }
    }

    [Fact]
    public void ModelFileNamesAndHashesAreDistinct()
    {
        Assert.Equal(WhisperModels.All.Count, WhisperModels.All.Select(m => m.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(WhisperModels.All.Count, WhisperModels.All.Select(m => m.Sha256).Distinct().Count());
    }

    [Theory]
    [InlineData(TranscriptionQuality.Fast, "ggml-small-q5_1.bin", 190_085_487L, "small")]
    [InlineData(TranscriptionQuality.Medium, "ggml-medium-q5_0.bin", 539_212_467L, "medium")]
    [InlineData(TranscriptionQuality.Faithful, "ggml-large-v2-q5_0.bin", 1_080_732_091L, "large.v2")]
    public void TheThreeModelsAreTheOnesTheContractNames(TranscriptionQuality quality, string file, long bytes, string preset)
    {
        var model = WhisperModels.For(quality);

        Assert.Equal((file, bytes, preset), (model.FileName, model.Bytes, model.DtwPreset));
    }

    [Fact]
    public void AnUnknownQualityIsRefused()
        => Assert.Throws<ArgumentOutOfRangeException>(() => WhisperModels.For((TranscriptionQuality)99));

    [Fact]
    public void TheEnginePackageIsPinnedAndListsThe13Files()
    {
        var engine = WhisperModels.Engine;

        Assert.Equal("b5907", engine.Tag);
        Assert.Equal("github.com", new Uri(engine.Url).Host);
        Assert.Equal("https", new Uri(engine.Url).Scheme);
        Assert.Contains(engine.Tag, engine.Url);
        Assert.EndsWith("/" + engine.FileName, engine.Url);
        Assert.Equal(9_168_428, engine.Bytes);
        Assert.Matches(Sha256Shape(), engine.Sha256);
        Assert.Equal("Release/", engine.ArchiveFolder);
        Assert.Equal(13, engine.Files.Count);
        Assert.Equal(13, engine.Files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(WhisperModels.CliFileName, engine.Files);
        Assert.Equal(9, engine.Files.Count(f => f.StartsWith("ggml-cpu-", StringComparison.Ordinal)));
        Assert.All(engine.Files, file => Assert.Equal(file, Path.GetFileName(file)));
    }
}
