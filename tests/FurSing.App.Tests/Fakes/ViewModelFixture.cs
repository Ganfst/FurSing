using FurSing.App.ViewModels;
using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Un viewmodel con reproductor y diálogos falsos y una carpeta temporal propia que se borra al
/// terminar. Ningún test toca AppData ni Documentos.
/// </summary>
public sealed class ViewModelFixture : IDisposable
{
    public ViewModelFixture()
    {
        Folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);

        SettingsPath = Path.Combine(Folder, "settings.json");
        Setup = new FakeTranscriptionSetup(Path.Combine(Folder, "whisper"));
        ViewModel = new MainViewModel(
            Dialogs, Player, SettingsPath, ffmpegLocator: () => FfmpegPath, shellIntegration: Shell, appearance: Appearance,
            backgroundSources: Backgrounds, transcriptionEngine: Engine, transcriptionSetup: Setup,
            openTranscriptionFolder: OpenedFolders.Add, transcriptionClock: () => Clock,
            audioDuration: path => Durations.TryGetValue(Path.GetFileName(path), out var duration) ? duration : DefaultDuration)
        {
            DefaultProjectsFolder = Path.Combine(Folder, "Proyectos"),
        };
    }

    public string Folder { get; }

    public FakeTranscriptionEngine Engine { get; } = new();

    public FakeTranscriptionSetup Setup { get; }

    /// <summary>Carpetas que el viewmodel habría abierto en el Explorador.</summary>
    public List<string> OpenedFolders { get; } = [];

    /// <summary>Reloj de la transcripción, en milisegundos; lo mueve el test.</summary>
    public long Clock { get; set; }

    /// <summary>Duración por nombre de archivo; los que no están tienen <see cref="DefaultDuration"/>, y <c>null</c> los hace ilegibles.</summary>
    public Dictionary<string, int?> Durations { get; } = [];

    public int? DefaultDuration { get; set; } = 60000;

    public FakeBackgroundSourceFactory Backgrounds { get; } = new();

    /// <summary>Lo que devuelve el localizador de ffmpeg del viewmodel; <c>null</c> simula que no está.</summary>
    public string? FfmpegPath { get; set; } = @"C:\fake\ffmpeg.exe";

    public FakeAudioPlayer Player { get; } = new();

    public string SettingsPath { get; }

    public FakeDialogService Dialogs { get; } = new();

    public FakeShellIntegration Shell { get; } = new();

    public FakeAppearance Appearance { get; } = new();

    public MainViewModel ViewModel { get; }

    /// <summary>Crea un archivo cualquiera (el reproductor falso no lo lee) y devuelve su ruta completa.</summary>
    public string CreateFile(string name, string content = "x")
    {
        var path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Guarda el proyecto en la carpeta temporal y devuelve la ruta del archivo.</summary>
    public string SaveProject(KaraokeProject project, string name = "demo.fursing")
    {
        var path = Path.Combine(Folder, name);
        ProjectFile.Save(project, path);
        return path;
    }

    /// <summary>
    /// Proyecto de dos frases ("Hola mundo" y "adiós luna") con audio de 60 s. Con <paramref name="synced"/>
    /// las cuatro palabras tienen tiempos coherentes.
    /// </summary>
    public static KaraokeProject CreateProject(string? audioPath, bool synced = true, int durationMs = 60000)
    {
        var project = new KaraokeProject
        {
            Metadata = new SongMetadata { Title = "Canción", Artist = "Artista", Album = "Álbum" },
            Language = "en",
            Lines = LyricsParser.Parse("Hola mundo\nadiós luna"),
            Audio = audioPath is null ? null : new AudioReference { Path = audioPath, DurationMs = durationMs },
        };

        if (synced)
        {
            var words = project.Lines.SelectMany(line => line.Words).ToList();
            for (var i = 0; i < words.Count; i++)
            {
                words[i].StartMs = 1000 + i * 500;
                words[i].EndMs = 1500 + i * 500;
            }
        }

        return project;
    }

    public void Dispose()
    {
        ViewModel.Dispose();
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Una carpeta temporal que no se puede borrar no debe tumbar el test.
        }
    }
}
