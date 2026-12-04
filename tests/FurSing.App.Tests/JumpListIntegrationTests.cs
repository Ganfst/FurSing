using FurSing.App.Resources;
using FurSing.App.Services;

namespace FurSing.App.Tests;

public sealed class JumpListIntegrationTests
{
    private const string Exe = @"C:\App\FurSing.exe";

    [Fact]
    public void CreateTasks_BuildsOneTaskPerExistingFileInOrder()
    {
        var paths = new[] { @"C:\a\uno.fursing", @"C:\a\falta.fursing", @"C:\b\dos.fursing" };

        var tasks = JumpListIntegration.CreateTasks(paths, Exe, p => !p.Contains("falta"));

        Assert.Equal(new[] { "uno", "dos" }, tasks.Select(t => t.Title));
        Assert.Equal(new[] { paths[0], paths[2] }, tasks.Select(t => t.Description));
    }

    [Fact]
    public void CreateTasks_FillsApplicationArgumentsAndCategory()
    {
        var tasks = JumpListIntegration.CreateTasks(new[] { @"C:\a b\x.fursing" }, Exe, _ => true);

        var task = Assert.Single(tasks);
        Assert.Equal(Exe, task.ApplicationPath);
        Assert.Equal(Exe, task.IconResourcePath);
        Assert.Equal(0, task.IconResourceIndex);
        Assert.Equal("\"C:\\a b\\x.fursing\"", task.Arguments);
        Assert.Equal(Strings.JumpListRecentCategory, task.CustomCategory);
    }

    [Fact]
    public void CreateTasks_NoPaths_ReturnsEmpty()
    {
        Assert.Empty(JumpListIntegration.CreateTasks(Array.Empty<string>(), Exe, _ => true));
    }
}
