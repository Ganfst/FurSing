using System.Text.Json;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.Core.Tests;

/// <summary>Guardar y abrir en disco: rutas relativas y sustitución del archivo.</summary>
public sealed class ProjectFileStorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Save_then_load_preserves_every_field()
    {
        var original = ProjectFileTests.CreateFullProject();
        var file = Path.Combine(_root, "completo.fursing");

        ProjectFile.Save(original, file);

        ProjectFileTests.AssertSameProject(original, ProjectFile.Load(file));
    }

    [Fact]
    public void Paths_inside_the_project_folder_are_stored_relative()
    {
        var audio = Path.Combine(_root, "media", "canción.mp3");
        var background = Path.Combine(_root, "fondo.jpg");
        var file = Path.Combine(_root, "demo.fursing");

        ProjectFile.Save(CreateProject(audio, background), file);

        using var document = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal("media/canción.mp3", document.RootElement.GetProperty("audio").GetProperty("path").GetString());
        Assert.Equal("fondo.jpg", document.RootElement.GetProperty("style").GetProperty("background").GetString());
    }

    [Fact]
    public void Paths_outside_the_project_folder_are_stored_absolute()
    {
        var projectFolder = Directory.CreateDirectory(Path.Combine(_root, "proyecto")).FullName;
        var audio = Path.Combine(_root, "otra carpeta", "tema.mp3");
        var file = Path.Combine(projectFolder, "demo.fursing");

        ProjectFile.Save(CreateProject(audio, background: null), file);

        using var document = JsonDocument.Parse(File.ReadAllText(file));
        Assert.Equal(audio, document.RootElement.GetProperty("audio").GetProperty("path").GetString());
        Assert.Equal(audio, ProjectFile.Load(file).Audio?.Path);
    }

    [Fact]
    public void Load_resolves_relative_paths_against_the_project_folder()
    {
        var audio = Path.Combine(_root, "media", "canción.mp3");
        var background = Path.Combine(_root, "fondo.jpg");
        var file = Path.Combine(_root, "demo.fursing");
        ProjectFile.Save(CreateProject(audio, background), file);

        var loaded = ProjectFile.Load(file);

        Assert.Equal(audio, loaded.Audio?.Path);
        Assert.Equal(background, loaded.Style.Background);
    }

    [Fact]
    public void Moving_the_project_folder_keeps_relative_paths_working()
    {
        var before = Directory.CreateDirectory(Path.Combine(_root, "antes")).FullName;
        var after = Directory.CreateDirectory(Path.Combine(_root, "después")).FullName;
        ProjectFile.Save(CreateProject(Path.Combine(before, "tema.mp3"), background: null), Path.Combine(before, "demo.fursing"));

        File.Move(Path.Combine(before, "demo.fursing"), Path.Combine(after, "demo.fursing"));
        var loaded = ProjectFile.Load(Path.Combine(after, "demo.fursing"));

        Assert.Equal(Path.Combine(after, "tema.mp3"), loaded.Audio?.Path);
    }

    [Fact]
    public void Save_does_not_change_the_paths_of_the_project_in_memory()
    {
        var audio = Path.Combine(_root, "tema.mp3");
        var project = CreateProject(audio, background: null);

        ProjectFile.Save(project, Path.Combine(_root, "demo.fursing"));

        Assert.Equal(audio, project.Audio?.Path);
    }

    [Fact]
    public void Save_replaces_an_existing_file_and_leaves_no_temporary_file()
    {
        var file = Path.Combine(_root, "demo.fursing");
        var project = new KaraokeProject();
        project.Metadata.Title = "Primera versión";
        ProjectFile.Save(project, file);

        project.Metadata.Title = "Segunda versión";
        ProjectFile.Save(project, file);

        Assert.Equal("Segunda versión", ProjectFile.Load(file).Metadata.Title);
        Assert.Equal([file], Directory.GetFiles(_root));
    }

    [Fact]
    public void Load_reports_a_file_that_is_not_a_project()
    {
        var file = Path.Combine(_root, "roto.fursing");
        File.WriteAllText(file, "esto no es un proyecto");

        var exception = Assert.Throws<ProjectFormatException>(() => ProjectFile.Load(file));

        Assert.Equal(ProjectFormatError.InvalidJson, exception.Error);
    }

    private static KaraokeProject CreateProject(string audio, string? background) => new()
    {
        Audio = new AudioReference { Path = audio, DurationMs = 1000 },
        Style = new KaraokeStyle { Background = background },
    };
}
