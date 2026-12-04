using System.Text.Json;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.Core.Tests;

public class ProjectFileTests
{
    // El ejemplo de la sección 6 de la especificación.
    private const string DocumentedExample = """
        {
          "formatVersion": 2,
          "metadata": { "title": "Mi canción", "artist": "Artista", "album": "Álbum" },
          "languages": ["es"],
          "audio": { "path": "cancion.mp3", "durationMs": 215000 },
          "lines": [
            {
              "startsStanza": true,
              "words": [
                { "text": "Hola,", "startMs": 12340, "endMs": 12800 },
                { "text": "mundo", "startMs": 12800, "endMs": 13650 }
              ]
            }
          ],
          "style": {
            "background": "fondo.jpg",
            "fontFamily": "Segoe UI",
            "fontSize": 64,
            "textColor": "#FFFFFF",
            "highlightColor": "#FF3B30",
            "lineSpacing": 1.2,
            "alignment": "center",
            "linesToDisplay": 2
          },
          "export": { "width": 1920, "height": 1080, "fps": 30 }
        }
        """;

    [Fact]
    public void Round_trip_preserves_every_field()
    {
        var original = CreateFullProject();

        var restored = ProjectFile.Deserialize(ProjectFile.Serialize(original));

        AssertSameProject(original, restored);
    }

    [Fact]
    public void Round_trip_preserves_a_new_empty_project()
    {
        var restored = ProjectFile.Deserialize(ProjectFile.Serialize(new KaraokeProject()));

        AssertSameProject(new KaraokeProject(), restored);
        Assert.Null(restored.Audio);
        Assert.Null(restored.Style.Background);
    }

    [Fact]
    public void Deserialize_reads_the_documented_example()
    {
        var project = ProjectFile.Deserialize(DocumentedExample);

        Assert.Equal("Mi canción", project.Metadata.Title);
        Assert.Equal("Álbum", project.Metadata.Album);
        Assert.Equal("cancion.mp3", project.Audio?.Path);
        Assert.Equal(215000, project.Audio?.DurationMs);
        var line = Assert.Single(project.Lines);
        Assert.True(line.StartsStanza);
        Assert.Equal(2, line.Words.Count);
        Assert.Equal("Hola,", line.Words[0].Text);
        Assert.Equal(12340, line.Words[0].StartMs);
        Assert.Equal(13650, line.Words[1].EndMs);
        Assert.Equal("fondo.jpg", project.Style.Background);
        Assert.Equal(new RgbColor(0xFF, 0x3B, 0x30), project.Style.HighlightColor);
        Assert.Equal(LyricsAlignment.Center, project.Style.Alignment);
        Assert.Equal(30, project.Export.Fps);
    }

    [Fact]
    public void Deserialize_uses_defaults_for_missing_sections()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 1 }""");

        AssertSameProject(new KaraokeProject(), project);
    }

    [Fact]
    public void Serialize_writes_format_version_first_and_explicit_nulls()
    {
        var project = new KaraokeProject
        {
            Lines = [new LyricLine { StartsStanza = true, Words = [new LyricWord { Text = "sola" }] }],
        };

        using var document = JsonDocument.Parse(ProjectFile.Serialize(project));
        var root = document.RootElement;

        Assert.Equal("formatVersion", root.EnumerateObject().First().Name);
        Assert.Equal(ProjectFile.CurrentFormatVersion, root.GetProperty("formatVersion").GetInt32());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("audio").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("style").GetProperty("background").ValueKind);
        var word = root.GetProperty("lines")[0].GetProperty("words")[0];
        Assert.Equal(JsonValueKind.Null, word.GetProperty("startMs").ValueKind);
        Assert.Equal(JsonValueKind.Null, word.GetProperty("endMs").ValueKind);
    }

    [Fact]
    public void Serialize_writes_colors_as_hex_and_alignment_as_text()
    {
        using var document = JsonDocument.Parse(ProjectFile.Serialize(CreateFullProject()));
        var style = document.RootElement.GetProperty("style");

        Assert.Equal("#123456", style.GetProperty("textColor").GetString());
        Assert.Equal("#ABCDEF", style.GetProperty("highlightColor").GetString());
        Assert.Equal("right", style.GetProperty("alignment").GetString());
    }

    [Fact]
    public void Serialize_keeps_accents_and_apostrophes_readable()
    {
        var json = ProjectFile.Serialize(CreateFullProject());

        Assert.Contains("\"Canción de prueba\"", json);
        Assert.Contains("\"Los Ñandúes\"", json);
        Assert.Contains("\"Don't stop\"", json);
    }

    [Theory]
    [InlineData("")]
    [InlineData("esto no es JSON")]
    [InlineData("{ \"formatVersion\": 1")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Deserialize_rejects_text_that_is_not_a_json_object(string json)
    {
        AssertFormatError(ProjectFormatError.InvalidJson, json);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "formatVersion": "1" }""")]
    [InlineData("""{ "formatVersion": 1.5 }""")]
    [InlineData("""{ "formatVersion": 0 }""")]
    [InlineData("""{ "formatVersion": null }""")]
    public void Deserialize_rejects_a_missing_or_invalid_format_version(string json)
    {
        AssertFormatError(ProjectFormatError.InvalidFormatVersion, json);
    }

    [Fact]
    public void Deserialize_rejects_a_newer_format_version()
    {
        AssertFormatError(ProjectFormatError.UnsupportedVersion, """{ "formatVersion": 6 }""");
    }

    [Theory]
    [InlineData("""{ "formatVersion": 1, "style": null }""")]
    [InlineData("""{ "formatVersion": 1, "lines": null }""")]
    [InlineData("""{ "formatVersion": 1, "lines": [null] }""")]
    [InlineData("""{ "formatVersion": 1, "lines": [{ "words": [null] }] }""")]
    [InlineData("""{ "formatVersion": 1, "lines": [{ "words": [{ "startMs": 1 }] }] }""")]
    [InlineData("""{ "formatVersion": 1, "audio": { "durationMs": 5 } }""")]
    [InlineData("""{ "formatVersion": 1, "style": { "textColor": "rojo" } }""")]
    [InlineData("""{ "formatVersion": 1, "style": { "alignment": "diagonal" } }""")]
    [InlineData("""{ "formatVersion": 1, "style": { "alignment": 7 } }""")]
    [InlineData("""{ "formatVersion": 1, "export": { "fps": "treinta" } }""")]
    public void Deserialize_rejects_content_that_does_not_match_the_format(string json)
    {
        AssertFormatError(ProjectFormatError.InvalidContent, json);
    }

    [Fact]
    public void Deserialize_version_6_is_unsupported()
    {
        AssertFormatError(ProjectFormatError.UnsupportedVersion, """{ "formatVersion": 6, "languages": ["es"] }""");
    }

    [Fact]
    public void Deserialize_v1_file_with_language_loads_as_single_language_list()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 1, "language": "en", "metadata": { "title": "T" } }""");

        Assert.Equal(["en"], project.Languages);
        Assert.Equal("T", project.Metadata.Title);
        Assert.Empty(project.Lines);
    }

    [Fact]
    public void Deserialize_v1_file_with_regional_language_keeps_the_language_part()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 1, "language": "pt-BR" }""");

        Assert.Equal(["pt"], project.Languages);
    }

    [Fact]
    public void Deserialize_v1_file_without_language_defaults_to_es()
    {
        Assert.Equal(["es"], ProjectFile.Deserialize("""{ "formatVersion": 1 }""").Languages);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("1")]
    [InlineData("""["es"]""")]
    [InlineData("{}")]
    public void Deserialize_v1_language_not_a_string_is_invalid_content(string value)
    {
        AssertFormatError(ProjectFormatError.InvalidContent, $$"""{ "formatVersion": 1, "language": {{value}} }""");
    }

    [Theory]
    [InlineData("[]", "es")]
    [InlineData("""["", "xx1"]""", "es")]
    [InlineData("""["ES","es","en"]""", "es,en")]
    [InlineData("""["es","en","fr","de"]""", "es,en,fr")]
    [InlineData("""[" Fr "]""", "fr")]
    public void Deserialize_v2_normalizes_languages(string json, string expected)
    {
        var project = ProjectFile.Deserialize($$"""{ "formatVersion": 2, "languages": {{json}} }""");

        Assert.Equal(expected.Split(','), project.Languages);
    }

    [Theory]
    [InlineData("\"es\"")]
    [InlineData("[1]")]
    [InlineData("[null]")]
    [InlineData("null")]
    public void Deserialize_v2_languages_wrong_shape_is_invalid_content(string value)
    {
        AssertFormatError(ProjectFormatError.InvalidContent, $$"""{ "formatVersion": 2, "languages": {{value}} }""");
    }

    [Fact]
    public void Deserialize_v2_ignores_legacy_language_key()
    {
        var project = ProjectFile.Deserialize("""{ "formatVersion": 2, "language": "fr", "languages": ["en"] }""");

        Assert.Equal(["en"], project.Languages);
    }

    [Fact]
    public void Serialize_writes_current_version_languages_and_no_language_key()
    {
        using var document = JsonDocument.Parse(ProjectFile.Serialize(new KaraokeProject { Languages = ["en", "es"] }));
        var root = document.RootElement;

        var first = root.EnumerateObject().First();
        Assert.Equal("formatVersion", first.Name);
        Assert.Equal(ProjectFile.CurrentFormatVersion, first.Value.GetInt32());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("languages").ValueKind);
        Assert.False(root.TryGetProperty("language", out _));
    }

    [Fact]
    public void Serialize_repairs_an_invalid_language_list_without_touching_the_project()
    {
        var project = new KaraokeProject { Languages = ["ES", "es", "!"] };

        using var document = JsonDocument.Parse(ProjectFile.Serialize(project));

        Assert.Equal("es", Assert.Single(document.RootElement.GetProperty("languages").EnumerateArray()).GetString());
        Assert.Equal(["ES", "es", "!"], project.Languages);
    }

    [Fact]
    public void Roundtrip_two_languages_keeps_order()
    {
        var project = new KaraokeProject { Languages = ["en", "es"] };

        var loaded = ProjectFile.Deserialize(ProjectFile.Serialize(project));

        Assert.Equal(["en", "es"], loaded.Languages);
    }

    [Fact]
    public void Save_then_Load_v1_fixture_then_Save_writes_current_version()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FurSing-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "viejo.fursing");
            File.WriteAllText(path, """{ "formatVersion": 1, "language": "fr" }""");

            var project = ProjectFile.Load(path);
            ProjectFile.Save(project, path);

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(ProjectFile.CurrentFormatVersion, document.RootElement.GetProperty("formatVersion").GetInt32());
            Assert.Equal("fr", Assert.Single(document.RootElement.GetProperty("languages").EnumerateArray()).GetString());
            Assert.False(document.RootElement.TryGetProperty("language", out _));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void AssertFormatError(ProjectFormatError expected, string json)
    {
        var exception = Assert.Throws<ProjectFormatException>(() => ProjectFile.Deserialize(json));
        Assert.Equal(expected, exception.Error);
    }

    internal static KaraokeProject CreateFullProject() => new()
    {
        Metadata = new SongMetadata { Title = "Canción de prueba", Artist = "Los Ñandúes", Album = "Don't stop" },
        Language = "en",
        Audio = new AudioReference { Path = @"C:\Música\tema.mp3", DurationMs = 187_500 },
        Lines =
        [
            new LyricLine
            {
                StartsStanza = true,
                Words =
                [
                    new LyricWord { Text = "¡Hola,", StartMs = 1000, EndMs = 1400 },
                    new LyricWord { Text = "corazón!", StartMs = 1400, EndMs = 2250, Effect = WordEffect.Underline },
                ],
            },
            new LyricLine
            {
                Words = [new LyricWord { Text = "sin" }, new LyricWord { Text = "marcar" }],
            },
        ],
        Style = new KaraokeStyle
        {
            Background = @"C:\Imágenes\fondo.png",
            FontFamily = "Arial Black",
            FontSize = 48.5,
            TextColor = new RgbColor(0x12, 0x34, 0x56),
            HighlightColor = new RgbColor(0xAB, 0xCD, 0xEF),
            LineSpacing = 1.5,
            Alignment = LyricsAlignment.Right,
            LinesToDisplay = 3,
            Bold = false,
            Italic = true,
            LetterSpacing = 4.5,
            WordSpacing = 150,
            OutlineColor = new RgbColor(0x01, 0x02, 0x03),
            OutlineOpacity = 55,
            OutlineWidth = 12,
            ShadowColor = new RgbColor(0x0A, 0x0B, 0x0C),
            ShadowOpacity = 35,
            ShadowOffset = 6,
            ShadowBlur = 9,
            TextCase = TextCase.Upper,
            VerticalPosition = VerticalPosition.Bottom,
            VerticalMargin = 12,
            PageIn = PageTransition.SlideUp,
            PageOut = PageTransition.Zoom,
            TransitionMs = 750,
            WordEffect = WordEffect.Pop,
        },
        TitleCard = new TitleCard { Enabled = false, ShowArtist = false, ShowAlbum = true, DurationMs = 7000 },
        Export = new ExportSettings { Width = 1280, Height = 720, Fps = 60 },
    };

    internal static void AssertSameProject(KaraokeProject expected, KaraokeProject actual)
    {
        Assert.Equal(expected.Metadata.Title, actual.Metadata.Title);
        Assert.Equal(expected.Metadata.Artist, actual.Metadata.Artist);
        Assert.Equal(expected.Metadata.Album, actual.Metadata.Album);
        Assert.Equal(expected.Languages, actual.Languages);

        Assert.Equal(expected.Audio?.Path, actual.Audio?.Path);
        Assert.Equal(expected.Audio?.DurationMs, actual.Audio?.DurationMs);

        Assert.Equal(expected.Lines.Count, actual.Lines.Count);
        foreach (var (expectedLine, actualLine) in expected.Lines.Zip(actual.Lines))
        {
            Assert.Equal(expectedLine.StartsStanza, actualLine.StartsStanza);
            Assert.Equal(expectedLine.Words.Count, actualLine.Words.Count);
            foreach (var (expectedWord, actualWord) in expectedLine.Words.Zip(actualLine.Words))
            {
                Assert.Equal(expectedWord.Text, actualWord.Text);
                Assert.Equal(expectedWord.StartMs, actualWord.StartMs);
                Assert.Equal(expectedWord.EndMs, actualWord.EndMs);
            }
        }

        Assert.Equal(expected.Style.Background, actual.Style.Background);
        Assert.Equal(expected.Style.FontFamily, actual.Style.FontFamily);
        Assert.Equal(expected.Style.FontSize, actual.Style.FontSize);
        Assert.Equal(expected.Style.TextColor, actual.Style.TextColor);
        Assert.Equal(expected.Style.HighlightColor, actual.Style.HighlightColor);
        Assert.Equal(expected.Style.LineSpacing, actual.Style.LineSpacing);
        Assert.Equal(expected.Style.Alignment, actual.Style.Alignment);
        Assert.Equal(expected.Style.LinesToDisplay, actual.Style.LinesToDisplay);

        Assert.Equal(expected.Export.Width, actual.Export.Width);
        Assert.Equal(expected.Export.Height, actual.Export.Height);
        Assert.Equal(expected.Export.Fps, actual.Export.Fps);
    }
}
