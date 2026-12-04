using System.Text.Json;
using FurSing.Core.Settings;
using FurSing.Core.Timing;

namespace FurSing.Core.Tests.Settings;

/// <summary>Valores por defecto, límites y persistencia de las preferencias. Solo usa carpetas temporales.</summary>
public sealed class AppSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-settings-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string PathOf(string name) => Path.Combine(_root, name);

    [Fact]
    public void Defaults_are_zero_latency_and_the_default_cap()
    {
        var settings = new AppSettings();

        Assert.Equal(0, settings.LatencyCompensationMs);
        Assert.Equal(TimingRules.DefaultPhraseEndCapMs, settings.PhraseEndCapMs);
    }

    [Theory]
    [InlineData(-5, 300, 0, 300)]
    [InlineData(5000, 99999, 1000, 10000)]
    [InlineData(250, 2000, 250, 2000)]
    [InlineData(0, 0, 0, 300)]
    [InlineData(1000, 10000, 1000, 10000)]
    public void Clamp_forces_both_values_into_range(int latency, int cap, int expectedLatency, int expectedCap)
    {
        var settings = new AppSettings { LatencyCompensationMs = latency, PhraseEndCapMs = cap };

        settings.Clamp();

        Assert.Equal((expectedLatency, expectedCap), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Fact]
    public void Load_of_a_missing_file_returns_the_defaults()
    {
        var settings = AppSettingsStore.Load(PathOf("no-existe.json"));

        Assert.Equal((0, 1500), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("esto no es json")]
    [InlineData("{ \"latencyCompensationMs\": ")]
    [InlineData("null")]
    [InlineData("[1, 2]")]
    [InlineData("42")]
    [InlineData("{ \"latencyCompensationMs\": \"mucho\", \"phraseEndCapMs\": 2000 }")]
    [InlineData("{ \"latencyCompensationMs\": 100, \"phraseEndCapMs\": true }")]
    [InlineData("{ \"latencyCompensationMs\": 1.5 }")]
    [InlineData("{ \"latencyCompensationMs\": {} }")]
    public void Load_of_invalid_content_returns_the_defaults(string content)
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, content);

        var settings = AppSettingsStore.Load(file);

        Assert.Equal((0, 1500), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Fact]
    public void Load_of_an_unreadable_path_returns_the_defaults()
    {
        var folder = Directory.CreateDirectory(PathOf("carpeta")).FullName;

        var settings = AppSettingsStore.Load(folder);

        Assert.Equal((0, 1500), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Fact]
    public void Load_reads_camel_case_ignores_unknown_properties_and_clamps()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 4000, \"phraseEndCapMs\": 100, \"tema\": \"oscuro\" }");

        var settings = AppSettingsStore.Load(file);

        Assert.Equal((1000, 300), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Fact]
    public void Load_of_a_partial_file_keeps_the_defaults_of_the_missing_properties()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 120 }");

        var settings = AppSettingsStore.Load(file);

        Assert.Equal((120, 1500), (settings.LatencyCompensationMs, settings.PhraseEndCapMs));
    }

    [Fact]
    public void Save_then_load_round_trips()
    {
        var file = PathOf("ajustes.json");

        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 180, PhraseEndCapMs = 2500 }, file);

        var loaded = AppSettingsStore.Load(file);
        Assert.Equal((180, 2500), (loaded.LatencyCompensationMs, loaded.PhraseEndCapMs));
    }

    [Fact]
    public void Save_writes_indented_camel_case_json()
    {
        var file = PathOf("ajustes.json");

        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 180, PhraseEndCapMs = 2500 }, file);

        var text = File.ReadAllText(file);
        Assert.Contains(Environment.NewLine, text.Trim());
        using var document = JsonDocument.Parse(text);
        Assert.Equal(180, document.RootElement.GetProperty("latencyCompensationMs").GetInt32());
        Assert.Equal(2500, document.RootElement.GetProperty("phraseEndCapMs").GetInt32());
    }

    [Fact]
    public void Save_creates_the_directory_and_leaves_no_temporary_file()
    {
        var file = Path.Combine(_root, "a", "b", "ajustes.json");

        AppSettingsStore.Save(new AppSettings(), file);

        Assert.True(File.Exists(file));
        Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
    }

    [Fact]
    public void Save_replaces_an_existing_file()
    {
        var file = PathOf("ajustes.json");
        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 10 }, file);

        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 20 }, file);

        Assert.Equal(20, AppSettingsStore.Load(file).LatencyCompensationMs);
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void Save_failure_propagates_and_deletes_the_temporary_file()
    {
        var destination = Directory.CreateDirectory(PathOf("ajustes.json")).FullName;   // no se puede sustituir un directorio por un archivo

        var error = Record.Exception(() => AppSettingsStore.Save(new AppSettings(), destination));

        Assert.True(error is IOException or UnauthorizedAccessException, $"Excepción inesperada: {error}");
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public void Failed_save_to_a_locked_file_keeps_the_original_content()
    {
        var file = PathOf("ajustes.json");
        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 77 }, file);
        var original = File.ReadAllText(file);

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Record.Exception(() => AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 99 }, file));
            Assert.True(error is IOException or UnauthorizedAccessException);
        }

        Assert.Equal(original, File.ReadAllText(file));
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void Store_throws_for_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Load(null!));
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Save(null!, PathOf("x.json")));
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Save(new AppSettings(), null!));
    }
}
