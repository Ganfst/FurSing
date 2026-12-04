using CommunityToolkit.Mvvm.Input;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;
using FurSing.Core.Transcription;

namespace FurSing.App.Tests;

/// <summary>Utilidades de las pruebas de la transcripción: nada arranca un programa, toca la red ni muestra una ventana.</summary>
public abstract class TranscriptionTestBase : ViewModelTestBase
{
    protected static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    protected TranscriptionViewModel T => Vm.Transcription;

    protected FakeTranscriptionEngine Engine => Fixture.Engine;

    protected FakeTranscriptionSetup Setup => Fixture.Setup;

    /// <summary>Abre un proyecto con audio y sin letra (o con ella, si <paramref name="lyrics"/>).</summary>
    protected Task OpenSongAsync(bool lyrics = false) => OpenAsync(project =>
    {
        if (!lyrics)
            project.Lines = [];
    });

    protected Task StartSong() => ((IAsyncRelayCommand)T.TranscribeSongCommand).ExecuteAsync(null);

    protected async Task RunSong() => await StartSong().WaitAsync(Limit);

    protected Task StartFolder() => ((IAsyncRelayCommand)T.TranscribeFolderCommand).ExecuteAsync(null);

    protected async Task RunFolder()
    {
        await StartFolder().WaitAsync(Limit);
        if (T.BatchTask is { } batch)
            await batch.WaitAsync(Limit);
    }

    /// <summary>Crea una carpeta con audios vacíos (el lector de duración es falso) y la deja como elección del diálogo.</summary>
    protected string SongsFolder(string name, params string[] files)
    {
        var folder = Path.Combine(Fixture.Folder, name);
        Directory.CreateDirectory(folder);
        foreach (var file in files)
            File.WriteAllText(Path.Combine(folder, file), "x");

        return folder;
    }

    protected void PickFolder(string folder)
    {
        Dialogs.FolderPicks.Enqueue(folder);
        Dialogs.Confirmations.Enqueue(true);
    }

    protected static TaskCompletionSource NewGate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>El motor se queda esperando en la primera petición y contesta al instante a las demás.</summary>
    protected (TaskCompletionSource Started, TaskCompletionSource Release) BlockFirstRequest()
    {
        var started = NewGate();
        var release = NewGate();
        var calls = 0;
        Engine.OnTranscribe = async (_, _, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.TrySetResult();
                await release.Task.WaitAsync(token);
            }

            return Engine.DefaultResult;
        };
        return (started, release);
    }

    protected static TranscriptionException Failure(TranscriptionFailure reason, string? details = null) =>
        new(reason, "fallo", details);
}
