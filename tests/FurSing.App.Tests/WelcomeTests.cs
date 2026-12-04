using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class WelcomeTests : IDisposable
{
    private readonly ViewModelFixture _fixture = new();

    private MainViewModel Vm => _fixture.ViewModel;

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void It_is_visible_at_the_start()
    {
        Assert.True(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void Save_and_SaveAs_are_disabled_while_it_is_visible_and_enabled_after()
    {
        Assert.False(Vm.SaveCommand.CanExecute(null));
        Assert.False(Vm.SaveAsCommand.CanExecute(null));

        Vm.DismissWelcomeCommand.Execute(null);

        Assert.True(Vm.SaveCommand.CanExecute(null));
        Assert.True(Vm.SaveAsCommand.CanExecute(null));
    }

    [Fact]
    public void DismissWelcome_hides_it()
    {
        Vm.DismissWelcomeCommand.Execute(null);

        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void The_first_modification_hides_it()
    {
        Vm.Document.MarkDirty();

        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void New_hides_it_and_it_does_not_come_back()
    {
        Vm.NewCommand.Execute(null);
        Assert.False(Vm.IsWelcomeVisible);

        Vm.NewCommand.Execute(null);
        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public async Task Opening_a_project_hides_it()
    {
        await Vm.OpenProjectAsync(_fixture.SaveProject(ViewModelFixture.CreateProject(null)));

        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void Saving_hides_it()
    {
        _fixture.Dialogs.ProjectSavePicks.Enqueue(Path.Combine(_fixture.Folder, "a.fursing"));

        Vm.SaveCommand.Execute(null);

        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public async Task OpenFilesAsync_with_a_path_hides_it_even_when_unsupported()
    {
        await Vm.OpenFilesAsync([_fixture.CreateFile("raro.xyz")]);

        Assert.False(Vm.IsWelcomeVisible);
        Assert.Single(_fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task OpenFilesAsync_without_paths_keeps_it()
    {
        await Vm.OpenFilesAsync([]);

        Assert.True(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void Loading_audio_hides_it()
    {
        Vm.IsLoadingAudio = true;

        Assert.False(Vm.IsWelcomeVisible);
    }

    [Fact]
    public void It_does_not_return_by_itself()
    {
        Vm.DismissWelcomeCommand.Execute(null);
        Vm.IsLoadingAudio = true;
        Vm.IsLoadingAudio = false;
        Vm.Document.MarkDirty();

        Assert.False(Vm.IsWelcomeVisible);
    }
}
