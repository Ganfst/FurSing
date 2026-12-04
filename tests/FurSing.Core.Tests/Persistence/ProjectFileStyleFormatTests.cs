using System.Text.Json;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.Core.Tests.Persistence;

public class ProjectFileStyleFormatTests
{
    [Fact]
    public void Round_trip_preserves_every_new_field()
    {
        var original = ProjectFileTests.CreateFullProject();

        var restored = ProjectFile.Deserialize(ProjectFile.Serialize(original));

        var a = original.Style;
        var b = restored.Style;
        Assert.Equal(a.Bold, b.Bold);
        Assert.Equal(a.Italic, b.Italic);
        Assert.Equal(a.LetterSpacing, b.LetterSpacing);
        Assert.Equal(a.WordSpacing, b.WordSpacing);
        Assert.Equal(a.OutlineColor, b.OutlineColor);
        Assert.Equal(a.OutlineOpacity, b.OutlineOpacity);
        Assert.Equal(a.OutlineWidth, b.OutlineWidth);
        Assert.Equal(a.ShadowColor, b.ShadowColor);
        Assert.Equal(a.ShadowOpacity, b.ShadowOpacity);
        Assert.Equal(a.ShadowOffset, b.ShadowOffset);
        Assert.Equal(a.ShadowBlur, b.ShadowBlur);
        Assert.Equal(a.TextCase, b.TextCase);
        Assert.Equal(a.VerticalPosition, b.VerticalPosition);
        Assert.Equal(a.VerticalMargin, b.VerticalMargin);
        Assert.Equal(a.PageIn, b.PageIn);
        Assert.Equal(a.PageOut, b.PageOut);
        Assert.Equal(a.TransitionMs, b.TransitionMs);
        Assert.Equal(a.WordEffect, b.WordEffect);
        Assert.Equal(original.TitleCard.Enabled, restored.TitleCard.Enabled);
        Assert.Equal(original.TitleCard.ShowArtist, restored.TitleCard.ShowArtist);
        Assert.Equal(original.TitleCard.ShowAlbum, restored.TitleCard.ShowAlbum);
        Assert.Equal(original.TitleCard.DurationMs, restored.TitleCard.DurationMs);
        Assert.Null(restored.Lines[0].Words[0].Effect);
        Assert.Equal(WordEffect.Underline, restored.Lines[0].Words[1].Effect);
    }

    [Fact]
    public void Serialize_writes_enums_as_lower_camel_text_and_omits_a_null_word_effect()
    {
        using var document = JsonDocument.Parse(ProjectFile.Serialize(ProjectFileTests.CreateFullProject()));
        var style = document.RootElement.GetProperty("style");

        Assert.Equal("upper", style.GetProperty("textCase").GetString());
        Assert.Equal("bottom", style.GetProperty("verticalPosition").GetString());
        Assert.Equal("slideUp", style.GetProperty("pageIn").GetString());
        Assert.Equal("zoom", style.GetProperty("pageOut").GetString());
        Assert.Equal("pop", style.GetProperty("wordEffect").GetString());
        var words = document.RootElement.GetProperty("lines")[0].GetProperty("words");
        Assert.False(words[0].TryGetProperty("effect", out _));
        Assert.Equal("underline", words[1].GetProperty("effect").GetString());
        Assert.Equal(7000, document.RootElement.GetProperty("titleCard").GetProperty("durationMs").GetInt32());
    }

    [Fact]
    public void Version_2_file_keeps_the_old_look_and_is_written_back_as_current_version()
    {
        var project = ProjectFile.Deserialize(
            """{ "formatVersion": 2, "languages": ["es"], "style": { "fontSize": 50 }, "lines": [{ "words": [{ "text": "a" }] }] }""");

        Assert.False(project.TitleCard.Enabled);
        Assert.Equal(PageTransition.None, project.Style.PageIn);
        Assert.Equal(PageTransition.None, project.Style.PageOut);
        Assert.True(project.Style.Bold);
        Assert.False(project.Style.Italic);
        Assert.Equal(0, project.Style.LetterSpacing);
        Assert.Equal(100, project.Style.WordSpacing);
        Assert.Equal(8, project.Style.OutlineWidth);
        Assert.Equal(80, project.Style.OutlineOpacity);
        Assert.Equal(0, project.Style.ShadowOffset);
        Assert.Equal(WordEffect.Wipe, project.Style.WordEffect);
        Assert.Equal(VerticalPosition.Middle, project.Style.VerticalPosition);
        Assert.Equal(50, project.Style.FontSize);

        using var document = JsonDocument.Parse(ProjectFile.Serialize(project));
        Assert.Equal(5, document.RootElement.GetProperty("formatVersion").GetInt32());
        Assert.Equal("a", project.Lines[0].Words[0].Text);
    }

    [Fact]
    public void Version_3_file_keeps_its_title_card_and_gets_no_page_transitions()
    {
        var project = ProjectFile.Deserialize(
            """{ "formatVersion": 3, "style": { "italic": true }, "titleCard": { "enabled": true, "durationMs": 2500 } }""");

        Assert.True(project.TitleCard.Enabled);
        Assert.Equal(2500, project.TitleCard.DurationMs);
        Assert.True(project.Style.Italic);
        Assert.Equal(PageTransition.None, project.Style.PageIn);
        Assert.Equal(PageTransition.None, project.Style.PageOut);
    }

    [Fact]
    public void Version_1_file_goes_through_both_migrations()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 1 }""");

        Assert.False(project.TitleCard.Enabled);
        Assert.Equal(PageTransition.None, project.Style.PageOut);
    }

    [Fact]
    public void Version_4_file_without_the_new_sections_takes_the_defaults_of_a_new_project()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 4 }""");

        Assert.True(project.TitleCard.Enabled);
        Assert.Equal(PageTransition.Fade, project.Style.PageIn);
        Assert.Equal(300, project.Style.TransitionMs);
    }

    [Fact]
    public void Save_then_Load_a_version_2_file_then_Save_changes_nothing_else()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FurSing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "v2.fursing");
            File.WriteAllText(path, """{ "formatVersion": 2, "metadata": { "title": "T" }, "languages": ["en"] }""");

            ProjectFile.Save(ProjectFile.Load(path), path);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(5, document.RootElement.GetProperty("formatVersion").GetInt32());
            Assert.Equal("T", document.RootElement.GetProperty("metadata").GetProperty("title").GetString());
            Assert.False(document.RootElement.GetProperty("titleCard").GetProperty("enabled").GetBoolean());
            Assert.Equal("none", document.RootElement.GetProperty("style").GetProperty("pageIn").GetString());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("textCase", "\"gritando\"")]
    [InlineData("verticalPosition", "\"abajo\"")]
    [InlineData("pageIn", "\"explota\"")]
    [InlineData("pageOut", "\"\"")]
    [InlineData("wordEffect", "\"brillo\"")]
    public void Unknown_enum_text_is_repaired_to_the_default(string property, string value)
    {
        var project = ProjectFile.Deserialize($$"""{ "formatVersion": 4, "style": { "{{property}}": {{value}} } }""");

        var defaults = new KaraokeStyle();
        Assert.Equal(defaults.TextCase, project.Style.TextCase);
        Assert.Equal(defaults.VerticalPosition, project.Style.VerticalPosition);
        Assert.Equal(defaults.PageIn, project.Style.PageIn);
        Assert.Equal(defaults.PageOut, project.Style.PageOut);
        Assert.Equal(defaults.WordEffect, project.Style.WordEffect);
    }

    [Fact]
    public void Unknown_word_effect_text_is_repaired_to_null()
    {
        var project = ProjectFile.Deserialize(
            """{ "formatVersion": 4, "lines": [{ "words": [{ "text": "a", "effect": "brillo" }, { "text": "b", "effect": "POP" }] }] }""");

        Assert.Null(project.Lines[0].Words[0].Effect);
        Assert.Equal(WordEffect.Pop, project.Lines[0].Words[1].Effect);
    }

    [Fact]
    public void Out_of_range_numbers_are_clamped()
    {
        var project = ProjectFile.Deserialize(
            """
            { "formatVersion": 4,
              "style": { "letterSpacing": -90, "wordSpacing": 9999, "outlineOpacity": 500, "outlineWidth": -1,
                         "shadowOpacity": 101, "shadowOffset": 80, "shadowBlur": 1e300, "verticalMargin": 99,
                         "transitionMs": 99999999999 },
              "titleCard": { "durationMs": 5 } }
            """);

        var style = project.Style;
        Assert.Equal(StyleLimits.MinLetterSpacing, style.LetterSpacing);
        Assert.Equal(StyleLimits.MaxWordSpacing, style.WordSpacing);
        Assert.Equal(100, style.OutlineOpacity);
        Assert.Equal(0, style.OutlineWidth);
        Assert.Equal(100, style.ShadowOpacity);
        Assert.Equal(StyleLimits.MaxShadowOffset, style.ShadowOffset);
        Assert.Equal(StyleLimits.MaxShadowBlur, style.ShadowBlur);
        Assert.Equal(StyleLimits.MaxVerticalMargin, style.VerticalMargin);
        Assert.Equal(StyleLimits.MaxTransitionMs, style.TransitionMs);
        Assert.Equal(StyleLimits.MinTitleCardDurationMs, project.TitleCard.DurationMs);
    }

    [Theory]
    [InlineData("""{ "formatVersion": 4, "style": { "italic": "si" } }""")]
    [InlineData("""{ "formatVersion": 4, "style": { "letterSpacing": "mucho" } }""")]
    [InlineData("""{ "formatVersion": 4, "style": { "pageIn": 3 } }""")]
    [InlineData("""{ "formatVersion": 4, "style": { "outlineColor": "negro" } }""")]
    [InlineData("""{ "formatVersion": 4, "titleCard": { "enabled": "yes" } }""")]
    [InlineData("""{ "formatVersion": 4, "titleCard": null }""")]
    [InlineData("""{ "formatVersion": 4, "lines": [{ "words": [{ "text": "a", "effect": 2 }] }] }""")]
    public void Wrong_json_type_is_invalid_content(string json)
    {
        var exception = Assert.Throws<ProjectFormatException>(() => ProjectFile.Deserialize(json));
        Assert.Equal(ProjectFormatError.InvalidContent, exception.Error);
    }
}
