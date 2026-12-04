using System.IO;
using System.Windows;
using FurSing.App.Services;
using FurSing.App.ViewModels;
using FurSing.Media;
using FurSing.Media.Transcription;

namespace FurSing.App;

public partial class App : Application
{
    /// <summary>
    /// Si es <c>false</c>, el arranque no crea ni muestra la ventana principal. WPF ejecuta
    /// <see cref="OnStartup"/> en cuanto se atiende la cola de mensajes, aunque nadie llame a
    /// <c>Run</c>: una herramienta que solo quiere los recursos de la aplicación para dibujar sus
    /// ventanas en memoria tiene que poder evitarlo, o abriría la app de verdad con los datos del usuario.
    /// </summary>
    internal static bool StartsMainWindow { get; set; } = true;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!StartsMainWindow)
            return;

        var settingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FurSing", "settings.json");

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var transcriptionSetup = new TranscriptionSetup(Path.Combine(localData, "FurSing", "whisper"));

        var window = new MainWindow();
        var viewModel = new MainViewModel(
            new DialogService(window), new AudioPlayer(), settingsFile, shellIntegration: new JumpListIntegration(), appearance: new WindowAppearance(),
            transcriptionEngine: new WhisperEngine(), transcriptionSetup: transcriptionSetup)
        {
            AutosaveFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FurSing", "autosave"),
            DefaultProjectsFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FurSing"),
            DefaultVideosFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "FurSing"),
        };
        window.DataContext = viewModel;
        window.Closed += (_, _) =>
        {
            viewModel.Dispose();
            transcriptionSetup.Dispose();
        };

        // Con archivos en la línea de comandos el proyecto se abre enseguida: la bienvenida no debe
        // verse ni un instante.
        if (e.Args.Length > 0)
            viewModel.SkipWelcome();

        // Windows pasa como argumentos los archivos soltados sobre el icono de la app o abiertos
        // con "Abrir con". Se tratan igual que los soltados en la ventana.
        async void OnContentRendered(object? sender, EventArgs args)
        {
            window.ContentRendered -= OnContentRendered;
            await viewModel.StartAsync(e.Args);
        }

        window.ContentRendered += OnContentRendered;

        window.Show();
    }
}
