using System.Text.Json;
using FurSing.Core.Settings;

namespace FurSing.Core.Tests.Settings;

/// <summary>Los dos ajustes de la guía de inicio: valores por defecto, archivo y nombres JSON.</summary>
public sealed class GuideSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-guide-settings-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Defaults_are_guide_not_seen_and_hints_on()
    {
        var settings = new AppSettings();

        Assert.False(settings.GuideSeen);
        Assert.True(settings.HintsEnabled);
    }

    [Fact]
    public void A_file_without_them_loads_the_defaults()
    {
        var file = Path.Combine(_root, "ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 120 }");

        var settings = AppSettingsStore.Load(file);

        Assert.False(settings.GuideSeen);
        Assert.True(settings.HintsEnabled);
        Assert.Equal(120, settings.LatencyCompensationMs);
    }

    [Fact]
    public void They_survive_a_round_trip_with_the_other_values()
    {
        var file = Path.Combine(_root, "ajustes.json");
        var settings = new AppSettings
        {
            GuideSeen = true,
            HintsEnabled = false,
            LatencyCompensationMs = 80,
            RecentProjects = [Path.Combine(_root, "a.fursing")],
        };

        AppSettingsStore.Save(settings, file);
        var loaded = AppSettingsStore.Load(file);

        Assert.True(loaded.GuideSeen);
        Assert.False(loaded.HintsEnabled);
        Assert.Equal(80, loaded.LatencyCompensationMs);
        Assert.Equal(settings.RecentProjects, loaded.RecentProjects);
    }

    [Fact]
    public void They_are_written_in_camel_case()
    {
        var file = Path.Combine(_root, "ajustes.json");

        AppSettingsStore.Save(new AppSettings { GuideSeen = true, HintsEnabled = false }, file);

        using var json = JsonDocument.Parse(File.ReadAllText(file));
        Assert.True(json.RootElement.GetProperty("guideSeen").GetBoolean());
        Assert.False(json.RootElement.GetProperty("hintsEnabled").GetBoolean());
    }
}
