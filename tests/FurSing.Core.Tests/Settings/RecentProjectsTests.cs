using System.Text.Json;
using FurSing.Core.Settings;

namespace FurSing.Core.Tests.Settings;

/// <summary>Reglas de la lista de proyectos recientes y su persistencia. Solo usa carpetas temporales.</summary>
public sealed class RecentProjectsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-recents-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string PathOf(string name) => Path.Combine(_root, name);

    [Fact]
    public void Add_puts_the_newest_first()
    {
        var list = new List<string>();

        Assert.True(RecentProjectList.Add(list, @"C:\a.fursing"));
        Assert.True(RecentProjectList.Add(list, @"C:\b.fursing"));

        Assert.Equal([@"C:\b.fursing", @"C:\a.fursing"], list);
    }

    [Fact]
    public void Add_of_the_first_entry_again_changes_nothing()
    {
        var list = new List<string> { @"C:\a.fursing", @"C:\b.fursing" };

        Assert.False(RecentProjectList.Add(list, @"C:\a.fursing"));

        Assert.Equal([@"C:\a.fursing", @"C:\b.fursing"], list);
    }

    [Fact]
    public void Add_moves_an_existing_entry_to_the_front_ignoring_case_and_keeps_the_new_spelling()
    {
        var list = new List<string> { @"C:\a.fursing", @"C:\Música\B.fursing", @"C:\c.fursing" };

        Assert.True(RecentProjectList.Add(list, @"c:\música\b.FURSING"));

        Assert.Equal([@"c:\música\b.FURSING", @"C:\a.fursing", @"C:\c.fursing"], list);
    }

    [Fact]
    public void Add_of_the_first_entry_with_another_spelling_replaces_it()
    {
        var list = new List<string> { @"C:\A.fursing", @"C:\b.fursing" };

        Assert.True(RecentProjectList.Add(list, @"C:\a.fursing"));

        Assert.Equal([@"C:\a.fursing", @"C:\b.fursing"], list);
    }

    [Fact]
    public void Add_keeps_at_most_ten_and_drops_the_oldest()
    {
        var list = new List<string>();
        for (var i = 1; i <= 12; i++)
            RecentProjectList.Add(list, $@"C:\{i}.fursing");

        Assert.Equal(RecentProjectList.MaxCount, list.Count);
        Assert.Equal(@"C:\12.fursing", list[0]);
        Assert.Equal(@"C:\3.fursing", list[^1]);
    }

    [Fact]
    public void Add_rejects_null_and_blank_paths()
    {
        var list = new List<string>();

        Assert.Throws<ArgumentNullException>(() => RecentProjectList.Add(null!, @"C:\a.fursing"));
        Assert.Throws<ArgumentNullException>(() => RecentProjectList.Add(list, null!));
        Assert.Throws<ArgumentException>(() => RecentProjectList.Add(list, "  "));
        Assert.Empty(list);
    }

    [Fact]
    public void Remove_takes_out_every_spelling_of_the_file()
    {
        var list = new List<string> { @"C:\a.fursing", @"C:\b.fursing", @"C:\A.FURSING" };

        Assert.True(RecentProjectList.Remove(list, @"c:\a.fursing"));

        Assert.Equal([@"C:\b.fursing"], list);
    }

    [Fact]
    public void Remove_of_an_unknown_file_changes_nothing()
    {
        var list = new List<string> { @"C:\a.fursing" };

        Assert.False(RecentProjectList.Remove(list, @"C:\otro.fursing"));

        Assert.Equal([@"C:\a.fursing"], list);
    }

    [Fact]
    public void Normalize_drops_blanks_and_repeats_and_cuts_to_ten()
    {
        var paths = new List<string?> { null, "", "  ", @"C:\a.fursing", @"c:\A.fursing" };
        for (var i = 1; i <= 15; i++)
            paths.Add($@"C:\{i}.fursing");

        var result = RecentProjectList.Normalize(paths);

        Assert.Equal(RecentProjectList.MaxCount, result.Count);
        Assert.Equal(@"C:\a.fursing", result[0]);
        Assert.Equal(@"C:\9.fursing", result[^1]);
    }

    [Fact]
    public void Normalize_of_null_is_an_empty_list()
    {
        Assert.Empty(RecentProjectList.Normalize(null));
    }

    [Fact]
    public void Settings_start_without_recent_projects()
    {
        Assert.Empty(new AppSettings().RecentProjects);
    }

    [Fact]
    public void Clamp_repairs_a_null_list()
    {
        var settings = new AppSettings { RecentProjects = null! };

        settings.Clamp();

        Assert.Empty(settings.RecentProjects);
    }

    [Fact]
    public void Save_then_load_round_trips_the_list_in_order()
    {
        var file = PathOf("ajustes.json");
        var settings = new AppSettings
        {
            LatencyCompensationMs = 120,
            RecentProjects = [@"C:\Música\Canción ñ.fursing", @"D:\otro.fursing"],
        };

        AppSettingsStore.Save(settings, file);
        var loaded = AppSettingsStore.Load(file);

        Assert.Equal([@"C:\Música\Canción ñ.fursing", @"D:\otro.fursing"], loaded.RecentProjects);
        Assert.Equal(120, loaded.LatencyCompensationMs);
    }

    [Fact]
    public void Save_writes_the_list_as_a_camel_case_array()
    {
        var file = PathOf("ajustes.json");

        AppSettingsStore.Save(new AppSettings { RecentProjects = [@"C:\a.fursing"] }, file);

        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var array = document.RootElement.GetProperty("recentProjects");
        Assert.Equal(JsonValueKind.Array, array.ValueKind);
        Assert.Equal(@"C:\a.fursing", array[0].GetString());
    }

    [Fact]
    public void Load_of_a_file_without_the_list_gives_an_empty_list()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 120 }");

        var loaded = AppSettingsStore.Load(file);

        Assert.Empty(loaded.RecentProjects);
        Assert.Equal(120, loaded.LatencyCompensationMs);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("\"C:\\\\a.fursing\"")]
    [InlineData("true")]
    [InlineData("{ \"a\": [1, 2], \"b\": { \"c\": 3 } }")]
    public void Load_takes_a_list_of_the_wrong_type_as_empty_and_keeps_the_other_settings(string value)
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, $"{{ \"recentProjects\": {value}, \"latencyCompensationMs\": 120, \"phraseEndCapMs\": 2000 }}");

        var loaded = AppSettingsStore.Load(file);

        Assert.Empty(loaded.RecentProjects);
        Assert.Equal((120, 2000), (loaded.LatencyCompensationMs, loaded.PhraseEndCapMs));
    }

    [Fact]
    public void Load_skips_entries_that_are_not_usable_paths()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(
            file,
            "{ \"recentProjects\": [1, \"C:\\\\a.fursing\", null, \"\", \"  \", { \"x\": [1] }, [\"anidado\"], true, \"c:\\\\A.FURSING\", \"D:\\\\b.fursing\"],"
            + " \"phraseEndCapMs\": 2000 }");

        var loaded = AppSettingsStore.Load(file);

        Assert.Equal([@"C:\a.fursing", @"D:\b.fursing"], loaded.RecentProjects);
        Assert.Equal(2000, loaded.PhraseEndCapMs);
    }

    [Fact]
    public void Load_cuts_a_list_that_is_too_long()
    {
        var file = PathOf("ajustes.json");
        var entries = string.Join(", ", Enumerable.Range(1, 25).Select(i => $"\"C:\\\\{i}.fursing\""));
        File.WriteAllText(file, $"{{ \"recentProjects\": [{entries}] }}");

        var loaded = AppSettingsStore.Load(file);

        Assert.Equal(RecentProjectList.MaxCount, loaded.RecentProjects.Count);
        Assert.Equal(@"C:\1.fursing", loaded.RecentProjects[0]);
        Assert.Equal(@"C:\10.fursing", loaded.RecentProjects[^1]);
    }

    [Fact]
    public void LoadRecentProjects_reads_what_is_on_disk()
    {
        var file = PathOf("ajustes.json");
        AppSettingsStore.Save(new AppSettings { RecentProjects = [@"C:\a.fursing", @"C:\b.fursing"] }, file);

        Assert.Equal([@"C:\a.fursing", @"C:\b.fursing"], AppSettingsStore.LoadRecentProjects(file));
    }

    [Fact]
    public void LoadRecentProjects_of_a_file_without_the_list_is_empty_and_not_null()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 120 }");

        var recents = AppSettingsStore.LoadRecentProjects(file);

        Assert.NotNull(recents);
        Assert.Empty(recents);
    }

    [Theory]
    [InlineData("esto no es json")]
    [InlineData("null")]
    [InlineData("{ \"latencyCompensationMs\": \"mucho\" }")]
    public void LoadRecentProjects_of_an_unusable_file_is_null(string content)
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, content);

        Assert.Null(AppSettingsStore.LoadRecentProjects(file));
    }

    [Fact]
    public void LoadRecentProjects_of_a_missing_file_is_null()
    {
        Assert.Null(AppSettingsStore.LoadRecentProjects(PathOf("no-existe.json")));
    }

    [Fact]
    public void TryLoad_of_a_missing_or_unreadable_file_is_null_and_not_defaults()
    {
        var broken = PathOf("roto.json");
        File.WriteAllText(broken, "no es json");

        Assert.Null(AppSettingsStore.TryLoad(PathOf("no-existe.json")));
        Assert.Null(AppSettingsStore.TryLoad(broken));
    }

    [Fact]
    public void TryLoad_reads_the_whole_file()
    {
        var file = PathOf("ajustes.json");
        File.WriteAllText(file, "{ \"guideSeen\": true, \"hintsEnabled\": false, \"latencyCompensationMs\": 80 }");

        var settings = AppSettingsStore.TryLoad(file);

        Assert.NotNull(settings);
        Assert.True(settings.GuideSeen);
        Assert.False(settings.HintsEnabled);
        Assert.Equal(80, settings.LatencyCompensationMs);
    }
}
