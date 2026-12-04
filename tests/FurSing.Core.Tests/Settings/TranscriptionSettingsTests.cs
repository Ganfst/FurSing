using FurSing.Core.Settings;
using FurSing.Core.Transcription;

namespace FurSing.Core.Tests.Settings;

public sealed class TranscriptionSettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("fursing-transcription-settings-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_default_level_is_medium()
    {
        Assert.Equal("medium", new AppSettings().TranscriptionQuality);
    }

    [Theory]
    [InlineData("fast", "fast")]
    [InlineData("medium", "medium")]
    [InlineData("faithful", "faithful")]
    [InlineData("Fast", "medium")]
    [InlineData("huge", "medium")]
    [InlineData("", "medium")]
    [InlineData(null, "medium")]
    public void Clamp_repairs_an_unknown_level_to_medium(string? stored, string expected)
    {
        var settings = new AppSettings { TranscriptionQuality = stored! };

        settings.Clamp();

        Assert.Equal(expected, settings.TranscriptionQuality);
    }

    [Fact]
    public void The_level_survives_a_round_trip_through_the_file_and_is_repaired_on_load()
    {
        var path = Path.Combine(_folder, "settings.json");
        AppSettingsStore.Save(new AppSettings { TranscriptionQuality = "faithful" }, path);
        Assert.Equal("faithful", AppSettingsStore.Load(path).TranscriptionQuality);

        File.WriteAllText(path, """{"TranscriptionQuality":"enorme"}""");
        Assert.Equal("medium", AppSettingsStore.Load(path).TranscriptionQuality);

        File.WriteAllText(path, """{"PhraseEndCapMs":1500}""");
        Assert.Equal("medium", AppSettingsStore.Load(path).TranscriptionQuality);
    }

    [Fact]
    public void Ids_and_levels_convert_both_ways()
    {
        foreach (var quality in Enum.GetValues<TranscriptionQuality>())
            Assert.Equal(quality, TranscriptionQualityIds.FromId(TranscriptionQualityIds.ToId(quality)));

        Assert.Equal(TranscriptionQuality.Medium, TranscriptionQualityIds.FromId("otro"));
    }
}
