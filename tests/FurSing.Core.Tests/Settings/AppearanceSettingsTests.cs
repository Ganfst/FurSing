using FurSing.Core.Settings;

namespace FurSing.Core.Tests.Settings;

/// <summary>El tema y el icono de la aplicación: valores por defecto, archivo y reparación.</summary>
public sealed class AppearanceSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-appearance-settings-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Defaults_are_system_theme_and_violet_icon()
    {
        var settings = new AppSettings();

        Assert.Equal("system", settings.Theme);
        Assert.Equal("violet", settings.AppIcon);
    }

    [Fact]
    public void A_file_without_them_loads_the_defaults()
    {
        var file = Path.Combine(_root, "ajustes.json");
        File.WriteAllText(file, "{ \"latencyCompensationMs\": 120 }");

        var settings = AppSettingsStore.Load(file);

        Assert.Equal("system", settings.Theme);
        Assert.Equal("violet", settings.AppIcon);
    }

    [Fact]
    public void They_survive_a_round_trip_and_use_camel_case_names()
    {
        var file = Path.Combine(_root, "ajustes.json");

        AppSettingsStore.Save(new AppSettings { Theme = "dark", AppIcon = "aurora" }, file);

        var loaded = AppSettingsStore.Load(file);
        Assert.Equal("dark", loaded.Theme);
        Assert.Equal("aurora", loaded.AppIcon);
        var text = File.ReadAllText(file);
        Assert.Contains("\"theme\"", text);
        Assert.Contains("\"appIcon\"", text);
    }

    [Theory]
    [InlineData("system")]
    [InlineData("light")]
    [InlineData("dark")]
    public void Every_known_theme_is_kept(string theme)
    {
        var settings = new AppSettings { Theme = theme };

        settings.Clamp();

        Assert.Equal(theme, settings.Theme);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Dark")]
    [InlineData("sepia")]
    [InlineData(null)]
    public void An_unknown_theme_is_repaired_to_system(string? theme)
    {
        var settings = new AppSettings { Theme = theme! };

        settings.Clamp();

        Assert.Equal("system", settings.Theme);
    }

    [Fact]
    public void Every_known_icon_is_kept()
    {
        Assert.Equal(6, AppIconIds.All.Count);
        foreach (var id in AppIconIds.All)
        {
            var settings = new AppSettings { AppIcon = id };

            settings.Clamp();

            Assert.Equal(id, settings.AppIcon);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Violet")]
    [InlineData("rainbow")]
    [InlineData(null)]
    public void An_unknown_icon_is_repaired_to_violet(string? icon)
    {
        var settings = new AppSettings { AppIcon = icon! };

        settings.Clamp();

        Assert.Equal("violet", settings.AppIcon);
    }

    [Fact]
    public void Loading_a_file_with_bad_values_repairs_them()
    {
        var file = Path.Combine(_root, "ajustes.json");
        File.WriteAllText(file, "{ \"theme\": \"neon\", \"appIcon\": null }");

        var settings = AppSettingsStore.Load(file);

        Assert.Equal("system", settings.Theme);
        Assert.Equal("violet", settings.AppIcon);
    }
}
