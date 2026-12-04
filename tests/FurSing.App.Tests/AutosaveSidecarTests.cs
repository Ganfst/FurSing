using System.Text.Json;
using FurSing.App.Services;

namespace FurSing.App.Tests;

public sealed class AutosaveSidecarTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));

    public AutosaveSidecarTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_file_holds_exactly_the_three_documented_properties()
    {
        var path = Path.Combine(_folder, "autosave-x.json");

        AutosaveSidecar.Create(@"C:\a\b.fursing").Write(path);

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(["processId", "originalPath", "savedAt"], json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(@"C:\a\b.fursing", AutosaveSidecar.TryRead(path)!.OriginalPath);
    }

    [Fact]
    public void Writing_leaves_no_temporary_file_and_replaces_an_existing_one()
    {
        var path = Path.Combine(_folder, "autosave-x.json");
        File.WriteAllText(path, "viejo");

        AutosaveSidecar.Create(null).Write(path);

        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.NotNull(AutosaveSidecar.TryRead(path));
    }

    [Fact]
    public void A_failed_write_deletes_the_temporary_file()
    {
        var path = Path.Combine(_folder, "autosave-x.json");
        Directory.CreateDirectory(path);

        Assert.ThrowsAny<Exception>(() => AutosaveSidecar.Create(null).Write(path));

        Assert.Empty(Directory.GetFiles(_folder));
    }
}
