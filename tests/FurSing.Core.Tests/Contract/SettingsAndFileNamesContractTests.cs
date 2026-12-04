using FurSing.Core.Persistence;
using FurSing.Core.Settings;
using FurSing.Core.Timing;

namespace FurSing.Core.Tests.Contract;

/// <summary>Sección 7 del contrato: ajustes y nombres de archivo, siempre en carpetas temporales.</summary>
public sealed class SettingsAndFileNamesContractTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "FurSingContract-" + Guid.NewGuid().ToString("N"));

    public SettingsAndFileNamesContractTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }

    private string Write(string content)
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void Defaults_and_clamp()
    {
        var s = new AppSettings();
        Assert.Equal(0, s.LatencyCompensationMs);
        Assert.Equal(TimingRules.DefaultPhraseEndCapMs, s.PhraseEndCapMs);

        s.LatencyCompensationMs = -5;
        s.PhraseEndCapMs = 10;
        s.Clamp();
        Assert.Equal(0, s.LatencyCompensationMs);
        Assert.Equal(300, s.PhraseEndCapMs);

        s.LatencyCompensationMs = 5000;
        s.PhraseEndCapMs = 99999;
        s.Clamp();
        Assert.Equal(1000, s.LatencyCompensationMs);
        Assert.Equal(10000, s.PhraseEndCapMs);

        s.LatencyCompensationMs = 1000;
        s.PhraseEndCapMs = 300;
        s.Clamp();
        Assert.Equal(1000, s.LatencyCompensationMs);
        Assert.Equal(300, s.PhraseEndCapMs);
    }

    [Fact]
    public void Load_missing_file_or_directory_returns_defaults()
    {
        var s = AppSettingsStore.Load(Path.Combine(_dir, "nope.json"));
        Assert.Equal(0, s.LatencyCompensationMs);
        Assert.Equal(1500, s.PhraseEndCapMs);
        s = AppSettingsStore.Load(Path.Combine(_dir, "no", "such", "dir", "x.json"));
        Assert.Equal(1500, s.PhraseEndCapMs);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{{ not json")]
    [InlineData("[1,2,3]")]
    [InlineData("null")]
    [InlineData("{\"latencyCompensationMs\":\"abc\"}")]
    [InlineData("{\"phraseEndCapMs\":{\"x\":1}}")]
    public void Load_garbage_or_wrong_types_returns_defaults(string content)
    {
        var s = AppSettingsStore.Load(Write(content));
        Assert.Equal(0, s.LatencyCompensationMs);
        Assert.Equal(1500, s.PhraseEndCapMs);
    }

    [Fact]
    public void Load_reads_camel_case_ignores_unknown_and_clamps()
    {
        var s = AppSettingsStore.Load(Write("{\"latencyCompensationMs\":120,\"foo\":1,\"phraseEndCapMs\":2000}"));
        Assert.Equal(120, s.LatencyCompensationMs);
        Assert.Equal(2000, s.PhraseEndCapMs);

        s = AppSettingsStore.Load(Write("{\"latencyCompensationMs\":5000,\"phraseEndCapMs\":50}"));
        Assert.Equal(1000, s.LatencyCompensationMs);
        Assert.Equal(300, s.PhraseEndCapMs);

        s = AppSettingsStore.Load(Write("{\"latencyCompensationMs\":200}"));
        Assert.Equal(200, s.LatencyCompensationMs);
        Assert.Equal(1500, s.PhraseEndCapMs);
    }

    [Fact]
    public void Save_creates_directory_writes_indented_camel_case_and_leaves_no_temp_files()
    {
        var path = Path.Combine(_dir, "a", "b", "settings.json");
        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 150, PhraseEndCapMs = 2500 }, path);

        var text = File.ReadAllText(path);
        Assert.Contains("\"latencyCompensationMs\": 150", text);
        Assert.Contains("\"phraseEndCapMs\": 2500", text);
        Assert.Contains("\n", text);
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!));

        var back = AppSettingsStore.Load(path);
        Assert.Equal(150, back.LatencyCompensationMs);
        Assert.Equal(2500, back.PhraseEndCapMs);

        // Sobrescribe un archivo existente.
        AppSettingsStore.Save(new AppSettings { LatencyCompensationMs = 10, PhraseEndCapMs = 400 }, path);
        Assert.Equal(10, AppSettingsStore.Load(path).LatencyCompensationMs);
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void Save_failure_propagates_deletes_the_temporary_file_and_leaves_the_destination_alone()
    {
        // El destino es una carpeta existente: mover el temporal encima falla.
        var dest = Path.Combine(_dir, "settings.json");
        Directory.CreateDirectory(dest);
        File.WriteAllText(Path.Combine(dest, "marker.txt"), "x");

        Assert.ThrowsAny<Exception>(() => AppSettingsStore.Save(new AppSettings(), dest));

        Assert.Equal(new[] { "settings.json" }, Directory.GetFileSystemEntries(_dir).Select(p => Path.GetFileName(p)).ToArray());
        Assert.True(File.Exists(Path.Combine(dest, "marker.txt")));
        // Cargar desde algo ilegible (una carpeta) no lanza y da los valores por defecto.
        Assert.Equal(1500, AppSettingsStore.Load(dest).PhraseEndCapMs);
    }

    [Fact]
    public void Sanitize_trims_again_after_cutting_at_120()
    {
        Assert.Equal(new string('a', 119), FileNames.Sanitize(new string('a', 119) + "." + new string('b', 10)));
        Assert.Equal(new string('a', 120), FileNames.Sanitize(new string('a', 120) + "<<<"));
    }

    [Theory]
    [InlineData("Mi canción", "Mi canción")]
    [InlineData("a<b>c:d\"e/f\\g|h?i*j", "a_b_c_d_e_f_g_h_i_j")]
    [InlineData("a\u0001b", "a_b")]
    [InlineData("a    b", "a b")]
    [InlineData("  .hola.  ", "hola")]
    [InlineData("", "proyecto")]
    [InlineData("...", "proyecto")]
    [InlineData("   ", "proyecto")]
    [InlineData("CON", "_CON")]
    [InlineData("con", "_con")]
    [InlineData("COM1", "_COM1")]
    [InlineData("LPT9.txt", "_LPT9.txt")]
    [InlineData("con.foo", "_con.foo")]
    [InlineData("nul ", "_nul")]
    [InlineData("aux.", "_aux")]
    [InlineData("COM0", "COM0")]
    [InlineData("CONSOLE", "CONSOLE")]
    [InlineData("PRN", "_PRN")]
    public void Sanitize_table(string name, string expected)
    {
        Assert.Equal(expected, FileNames.Sanitize(name));
    }

    [Fact]
    public void Sanitize_cuts_to_120_characters_then_trims_again_and_uses_the_fallback()
    {
        Assert.Equal(new string('a', 120), FileNames.Sanitize(new string('a', 130)));
        Assert.Equal(new string('a', 119), FileNames.Sanitize(new string('a', 119) + " " + new string('b', 20)));
        Assert.Equal("x", FileNames.Sanitize("???".Replace('?', '.'), "x"));
        Assert.Equal("proyecto", FileNames.Sanitize("  "));
    }
}
