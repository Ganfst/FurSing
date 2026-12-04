using FurSing.Core.Settings;

namespace FurSing.Core.Tests;

public sealed class PreviewSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "FurSingPreviewSettings-" + Guid.NewGuid().ToString("N"));

    public PreviewSettingsTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Defaults_are_original_and_30()
    {
        var settings = new AppSettings();
        Assert.Equal("original", settings.PreviewQuality);
        Assert.Equal(30, settings.PreviewFps);
    }

    [Theory]
    [InlineData("original", "original")]
    [InlineData("half", "half")]
    [InlineData("quarter", "quarter")]
    [InlineData("Half", "original")]
    [InlineData("", "original")]
    [InlineData(null, "original")]
    [InlineData("third", "original")]
    public void Clamp_repairs_quality(string? stored, string expected)
    {
        var settings = new AppSettings { PreviewQuality = stored! };
        settings.Clamp();
        Assert.Equal(expected, settings.PreviewQuality);
    }

    [Theory]
    [InlineData(15, 15)]
    [InlineData(24, 24)]
    [InlineData(30, 30)]
    [InlineData(60, 60)]
    [InlineData(0, 30)]
    [InlineData(-30, 30)]
    [InlineData(25, 30)]
    [InlineData(120, 30)]
    public void Clamp_repairs_fps(int stored, int expected)
    {
        var settings = new AppSettings { PreviewFps = stored };
        settings.Clamp();
        Assert.Equal(expected, settings.PreviewFps);
    }

    [Fact]
    public void Round_trip_and_repair_on_load()
    {
        var path = Path.Combine(_dir, "settings.json");
        AppSettingsStore.Save(new AppSettings { PreviewQuality = "quarter", PreviewFps = 60 }, path);
        var loaded = AppSettingsStore.Load(path);
        Assert.Equal("quarter", loaded.PreviewQuality);
        Assert.Equal(60, loaded.PreviewFps);

        File.WriteAllText(path, """{"PreviewQuality":"huge","PreviewFps":7}""");
        loaded = AppSettingsStore.Load(path);
        Assert.Equal("original", loaded.PreviewQuality);
        Assert.Equal(30, loaded.PreviewFps);
    }

    [Fact]
    public void Old_file_without_the_fields_loads_with_defaults()
    {
        var path = Path.Combine(_dir, "old.json");
        File.WriteAllText(path, """{"LatencyCompensationMs":50}""");
        var loaded = AppSettingsStore.Load(path);
        Assert.Equal("original", loaded.PreviewQuality);
        Assert.Equal(30, loaded.PreviewFps);
    }
}
