using System.Text.Json;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.Core.Tests.Persistence;

public class ProjectFileBackgroundFormatTests
{
    [Fact]
    public void New_style_has_the_documented_defaults()
    {
        var style = new KaraokeStyle();

        Assert.Equal(BackgroundMode.Default, style.BackgroundMode);
        Assert.Empty(style.BackgroundImages);
        Assert.Equal(8, style.SlideSeconds);
        Assert.Equal(800, style.SlideTransitionMs);
        Assert.Null(style.BackgroundVideo);
        Assert.Equal(0, style.BackgroundDim);
        Assert.False(style.BackgroundReactive);
        Assert.Equal(50, style.ReactiveStrength);
    }

    [Fact]
    public void Setters_clamp_and_the_list_is_never_null()
    {
        var style = new KaraokeStyle
        {
            SlideSeconds = 0,
            SlideTransitionMs = 99999,
            BackgroundDim = 500,
            ReactiveStrength = -4,
            BackgroundImages = null!,
        };

        Assert.Equal(StyleLimits.MinSlideSeconds, style.SlideSeconds);
        Assert.Equal(StyleLimits.MaxSlideTransitionMs, style.SlideTransitionMs);
        Assert.Equal(StyleLimits.MaxBackgroundDim, style.BackgroundDim);
        Assert.Equal(StyleLimits.MinReactiveStrength, style.ReactiveStrength);
        Assert.NotNull(style.BackgroundImages);
    }

    [Theory]
    [InlineData(double.NaN, StyleLimits.DefaultSlideSeconds)]
    [InlineData(1, 2)]
    [InlineData(30, 30)]
    [InlineData(1000, 60)]
    public void Slide_seconds_stay_within_their_limits(double value, double expected) =>
        Assert.Equal(expected, StyleLimits.ClampSlideSeconds(value));

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(-5, 0)]
    [InlineData(40, 40)]
    [InlineData(95, 80)]
    public void Dim_stays_within_its_limits(double value, double expected) =>
        Assert.Equal(expected, StyleLimits.ClampBackgroundDim(value));

    [Fact]
    public void Clamp_cuts_the_list_and_drops_empty_entries()
    {
        var style = new KaraokeStyle { BackgroundImages = ["", .. Enumerable.Range(0, 80).Select(i => $"f{i}.png")] };

        StyleLimits.Clamp(style);

        Assert.Equal(StyleLimits.MaxBackgroundImages, style.BackgroundImages.Count);
        Assert.Equal("f0.png", style.BackgroundImages[0]);
    }

    [Fact]
    public void Round_trip_keeps_every_background_field()
    {
        var original = new KaraokeProject
        {
            Style =
            {
                BackgroundMode = BackgroundMode.Slideshow,
                Background = "uno.png",
                BackgroundImages = ["a.png", "b.jpg"],
                SlideSeconds = 12.5,
                SlideTransitionMs = 1500,
                BackgroundVideo = "bucle.mp4",
                BackgroundDim = 35,
                BackgroundReactive = true,
                ReactiveStrength = 80,
            },
        };

        var restored = ProjectFile.Deserialize(ProjectFile.Serialize(original)).Style;

        Assert.Equal(BackgroundMode.Slideshow, restored.BackgroundMode);
        Assert.Equal("uno.png", restored.Background);
        Assert.Equal(["a.png", "b.jpg"], restored.BackgroundImages);
        Assert.Equal(12.5, restored.SlideSeconds);
        Assert.Equal(1500, restored.SlideTransitionMs);
        Assert.Equal("bucle.mp4", restored.BackgroundVideo);
        Assert.Equal(35, restored.BackgroundDim);
        Assert.True(restored.BackgroundReactive);
        Assert.Equal(80, restored.ReactiveStrength);
    }

    [Fact]
    public void Serialize_writes_version_5_and_the_mode_as_lower_camel_text()
    {
        var project = new KaraokeProject { Style = { BackgroundMode = BackgroundMode.Video } };

        using var document = JsonDocument.Parse(ProjectFile.Serialize(project));

        Assert.Equal(5, document.RootElement.GetProperty("formatVersion").GetInt32());
        Assert.Equal("video", document.RootElement.GetProperty("style").GetProperty("backgroundMode").GetString());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(1)]
    public void Older_file_with_a_background_image_migrates_to_image_mode(int version)
    {
        var project = ProjectFile.Deserialize($$"""{ "formatVersion": {{version}}, "style": { "background": "fondo.jpg" } }""");

        Assert.Equal(BackgroundMode.Image, project.Style.BackgroundMode);
        Assert.Equal("fondo.jpg", project.Style.Background);
        Assert.Empty(project.Style.BackgroundImages);
        Assert.Equal(0, project.Style.BackgroundDim);
    }

    [Theory]
    [InlineData("""{ "formatVersion": 4, "style": { "fontSize": 40 } }""")]
    [InlineData("""{ "formatVersion": 4, "style": { "background": "" } }""")]
    [InlineData("""{ "formatVersion": 4, "style": { "background": null } }""")]
    [InlineData("""{ "formatVersion": 4 }""")]
    [InlineData("""{ "formatVersion": 1 }""")]
    public void Older_file_without_a_background_image_migrates_to_default_mode(string json)
    {
        var project = ProjectFile.Deserialize(json);

        Assert.Equal(BackgroundMode.Default, project.Style.BackgroundMode);
        Assert.Equal(8, project.Style.SlideSeconds);
    }

    [Fact]
    public void Save_then_Load_a_version_4_file_rewrites_it_as_version_5()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FurSing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "v4.fursing");
            File.WriteAllText(path, """{ "formatVersion": 4, "style": { "background": "fondo.png" } }""");

            ProjectFile.Save(ProjectFile.Load(path), path);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var style = document.RootElement.GetProperty("style");
            Assert.Equal(5, document.RootElement.GetProperty("formatVersion").GetInt32());
            Assert.Equal("image", style.GetProperty("backgroundMode").GetString());
            Assert.Equal("fondo.png", style.GetProperty("background").GetString());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("backgroundMode", "\"nubes\"")]
    public void Unknown_mode_falls_back_to_the_default_mode(string property, string value)
    {
        var project = ProjectFile.Deserialize($$"""{ "formatVersion": 5, "style": { "{{property}}": {{value}} } }""");

        Assert.Equal(BackgroundMode.Default, project.Style.BackgroundMode);
    }

    [Fact]
    public void Mode_text_is_read_without_regard_to_case()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 5, "style": { "backgroundMode": "Slideshow" } }""");

        Assert.Equal(BackgroundMode.Slideshow, project.Style.BackgroundMode);
    }

    [Theory]
    [InlineData("slideSeconds", "0.5", 2)]
    [InlineData("slideSeconds", "900", 60)]
    [InlineData("slideTransitionMs", "-20", 0)]
    [InlineData("slideTransitionMs", "50000", 3000)]
    [InlineData("backgroundDim", "120", 80)]
    [InlineData("backgroundDim", "-1", 0)]
    [InlineData("reactiveStrength", "1000", 100)]
    [InlineData("reactiveStrength", "-9", 0)]
    public void Out_of_range_numbers_are_repaired(string property, string value, double expected)
    {
        var project = ProjectFile.Deserialize($$"""{ "formatVersion": 5, "style": { "{{property}}": {{value}} } }""");

        var style = project.Style;
        var actual = property switch
        {
            "slideSeconds" => style.SlideSeconds,
            "slideTransitionMs" => style.SlideTransitionMs,
            "backgroundDim" => style.BackgroundDim,
            _ => style.ReactiveStrength,
        };
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Image_list_drops_entries_that_are_not_non_empty_text_and_is_cut_at_the_limit()
    {
        var entries = string.Join(",", Enumerable.Range(0, 60).Select(i => $"\"f{i}.png\""));
        var project = ProjectFile.Deserialize(
            $$"""{ "formatVersion": 5, "style": { "backgroundImages": [ "", null, 7, {}, "bueno.png", {{entries}} ] } }""");

        var images = project.Style.BackgroundImages;
        Assert.Equal(StyleLimits.MaxBackgroundImages, images.Count);
        Assert.Equal("bueno.png", images[0]);
        Assert.Equal("f0.png", images[1]);
    }

    [Theory]
    [InlineData("""{ "formatVersion": 5, "style": { "backgroundImages": "a.png" } }""")]
    [InlineData("""{ "formatVersion": 5, "style": { "backgroundImages": null } }""")]
    [InlineData("""{ "formatVersion": 5, "style": { "backgroundImages": 3 } }""")]
    public void An_image_list_that_is_not_a_list_is_ignored(string json)
    {
        var project = ProjectFile.Deserialize(json);

        Assert.Empty(project.Style.BackgroundImages);
    }

    [Fact]
    public void Paths_are_stored_relative_inside_the_project_folder_and_absolute_outside()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FurSing-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "FurSing-fuera", "externa.png");
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "p.fursing");
            var project = new KaraokeProject
            {
                Style =
                {
                    BackgroundImages = [Path.Combine(folder, "fotos", "a.png"), outside],
                    BackgroundVideo = Path.Combine(folder, "bucle.mp4"),
                },
            };

            ProjectFile.Save(project, path);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var style = document.RootElement.GetProperty("style");
            Assert.Equal("fotos/a.png", style.GetProperty("backgroundImages")[0].GetString());
            Assert.Equal(outside, style.GetProperty("backgroundImages")[1].GetString());
            Assert.Equal("bucle.mp4", style.GetProperty("backgroundVideo").GetString());

            var loaded = ProjectFile.Load(path).Style;
            Assert.Equal(Path.Combine(folder, "fotos", "a.png"), loaded.BackgroundImages[0]);
            Assert.Equal(outside, loaded.BackgroundImages[1]);
            Assert.Equal(Path.Combine(folder, "bucle.mp4"), loaded.BackgroundVideo);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Missing_files_never_stop_a_project_from_opening()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FurSing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "p.fursing");
            File.WriteAllText(
                path,
                """{ "formatVersion": 5, "style": { "backgroundMode": "video", "backgroundVideo": "no-existe.mp4", "backgroundImages": ["tampoco.png"] } }""");

            var style = ProjectFile.Load(path).Style;

            Assert.Equal(BackgroundMode.Video, style.BackgroundMode);
            Assert.Equal(Path.Combine(folder, "no-existe.mp4"), style.BackgroundVideo);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
