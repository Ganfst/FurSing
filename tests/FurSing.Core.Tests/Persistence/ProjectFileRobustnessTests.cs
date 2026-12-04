using FurSing.Core.Persistence;

namespace FurSing.Core.Tests.Persistence;

/// <summary>Los dos arreglos de M3 en <see cref="ProjectFile"/>: limpieza del temporal al guardar y rutas inválidas al abrir.</summary>
public sealed class ProjectFileRobustnessTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("fursing-robustness-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Save_that_fails_moving_deletes_the_temporary_file_and_keeps_the_original()
    {
        var file = Path.Combine(_root, "demo.fursing");
        ProjectFile.Save(ProjectFileTests.CreateFullProject(), file);
        var original = File.ReadAllText(file);

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Record.Exception(() => ProjectFile.Save(ProjectFileTests.CreateFullProject(), file));
            Assert.True(error is IOException or UnauthorizedAccessException, $"Excepción inesperada: {error}");
        }

        Assert.Equal(original, File.ReadAllText(file));
        Assert.Equal([file], Directory.GetFiles(_root));
    }

    [Fact]
    public void Save_into_a_destination_that_is_a_directory_leaves_no_temporary_file()
    {
        var destination = Directory.CreateDirectory(Path.Combine(_root, "demo.fursing")).FullName;

        var error = Record.Exception(() => ProjectFile.Save(ProjectFileTests.CreateFullProject(), destination));

        Assert.True(error is IOException or UnauthorizedAccessException, $"Excepción inesperada: {error}");
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public void Save_that_fails_writing_the_temporary_file_propagates_the_original_exception()
    {
        var file = Path.Combine(_root, "demo.fursing");
        Directory.CreateDirectory(file + ".tmp");   // el temporal no se puede escribir: ya existe un directorio con ese nombre

        var error = Record.Exception(() => ProjectFile.Save(ProjectFileTests.CreateFullProject(), file));

        Assert.True(error is IOException or UnauthorizedAccessException, $"Excepción inesperada: {error}");
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData("{ \"formatVersion\": 1, \"audio\": { \"path\": \"a\\u0000b.mp3\" } }")]
    [InlineData("{ \"formatVersion\": 1, \"style\": { \"background\": \"fondo\\u0000.jpg\" } }")]
    public void Load_turns_a_rejected_stored_path_into_a_format_error(string json)
    {
        var file = Path.Combine(_root, "malo.fursing");
        File.WriteAllText(file, json);

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFile.Load(file));

        Assert.Equal(ProjectFormatError.InvalidContent, error.Error);
        Assert.NotNull(error.InnerException);
    }

    [Fact]
    public void Load_of_a_missing_file_keeps_propagating_the_io_exception()
    {
        Assert.Throws<FileNotFoundException>(() => ProjectFile.Load(Path.Combine(_root, "no-existe.fursing")));
    }

    [Fact]
    public void Load_of_a_directory_keeps_propagating_the_access_exception()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "carpeta.fursing")).FullName;

        Assert.ThrowsAny<Exception>(() => ProjectFile.Load(folder));
        Assert.IsNotType<ProjectFormatException>(Record.Exception(() => ProjectFile.Load(folder)));
    }

    [Fact]
    public void Load_still_works_with_valid_paths()
    {
        var file = Path.Combine(_root, "demo.fursing");
        var project = ProjectFileTests.CreateFullProject();
        ProjectFile.Save(project, file);

        ProjectFileTests.AssertSameProject(project, ProjectFile.Load(file));
    }
}
