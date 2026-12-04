using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>La sección «Transcripción» de Ajustes: los modelos, la carpeta donde viven y el runtime de Visual C++.</summary>
public sealed partial class TranscriptionSettingsViewModel : ObservableObject
{
    private readonly TranscriptionViewModel _transcription;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RuntimeStateText))]
    [NotifyPropertyChangedFor(nameof(RuntimeHint))]
    private bool _isRuntimeInstalled;

    internal TranscriptionSettingsViewModel(TranscriptionViewModel transcription)
    {
        _transcription = transcription;
        Models = [.. Enum.GetValues<TranscriptionQuality>().Select(quality => new TranscriptionModelItem(transcription, quality))];
        _isRuntimeInstalled = transcription.Setup.IsRuntimeInstalled;

        transcription.InstallationChanged += (_, _) => Refresh();
        transcription.PropertyChanged += OnTranscriptionPropertyChanged;
    }

    /// <summary>Los tres niveles, de la rápida a la fiel.</summary>
    public IReadOnlyList<TranscriptionModelItem> Models { get; }

    /// <summary>Carpeta donde se guardan el programa y los modelos.</summary>
    public string Folder => _transcription.Setup.Folder;

    /// <summary>«Instalado» o «No encontrado».</summary>
    public string RuntimeStateText => IsRuntimeInstalled ? Strings.TranscribeRuntimeInstalled : Strings.TranscribeRuntimeNotFound;

    /// <summary>Cómo conseguir el runtime; vacío si ya está.</summary>
    public string RuntimeHint => IsRuntimeInstalled ? "" : TranscriptionViewModel.RuntimeMissingText;

    [RelayCommand]
    private void OpenFolder() => _transcription.OpenSetupFolder();

    /// <summary>Vuelve a leer lo instalado y lo que está en uso.</summary>
    public void Refresh()
    {
        IsRuntimeInstalled = _transcription.Setup.IsRuntimeInstalled;
        foreach (var model in Models)
            model.Refresh();
    }

    private void OnTranscriptionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Lo que está en uso cambia al empezar o terminar un trabajo.
        if (e.PropertyName is nameof(TranscriptionViewModel.IsWorking) or nameof(TranscriptionViewModel.IsBatchRunning)
            or nameof(TranscriptionViewModel.IsDownloading))
        {
            foreach (var model in Models)
                model.Refresh();
        }
    }
}
