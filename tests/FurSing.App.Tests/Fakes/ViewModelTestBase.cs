using FurSing.App.ViewModels;
using FurSing.Core.Model;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Base de los tests de sincronización: viewmodel con reproductor y diálogos falsos, un reloj
/// controlado por el test y utilidades para abrir proyectos de cuatro palabras
/// (Hola mundo / adiós luna) con audio de 60 s.
/// </summary>
public abstract class ViewModelTestBase : IDisposable
{
    protected ViewModelTestBase()
    {
        Vm.TickSource = () => Now;
    }

    protected ViewModelFixture Fixture { get; } = new();

    protected FakeDialogService Dialogs => Fixture.Dialogs;

    protected FakeAudioPlayer Player => Fixture.Player;

    protected MainViewModel Vm => Fixture.ViewModel;

    /// <summary>Valor que devuelve el reloj del viewmodel.</summary>
    protected long Now { get; set; } = 1_000_000;

    public void Dispose() => Fixture.Dispose();

    /// <summary>Abre un proyecto de cuatro palabras. <paramref name="tweak"/> ajusta los tiempos antes de guardarlo.</summary>
    protected async Task OpenAsync(Action<KaraokeProject>? tweak = null, bool synced = false)
    {
        var project = ViewModelFixture.CreateProject(Fixture.CreateFile("a.mp3"), synced);
        tweak?.Invoke(project);
        await Vm.OpenProjectAsync(Fixture.SaveProject(project));
    }

    protected static void SetTimes(KaraokeProject project, int line, int word, int? start, int? end)
    {
        var target = project.Lines[line].Words[word];
        target.StartMs = start;
        target.EndMs = end;
    }

    protected LyricWord Word(int line, int word) => Vm.Document.Project.Lines[line].Words[word];

    protected void SetPosition(int milliseconds) => Player.Position = TimeSpan.FromMilliseconds(milliseconds);
}
