using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>Un nivel de la transcripción en Ajustes: su modelo, su tamaño, si está descargado y cómo borrarlo.</summary>
public sealed partial class TranscriptionModelItem : ObservableObject
{
    private readonly TranscriptionViewModel _transcription;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _isInstalled;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _isInUse;

    internal TranscriptionModelItem(TranscriptionViewModel transcription, TranscriptionQuality quality)
    {
        _transcription = transcription;
        Quality = quality;
        Name = transcription.QualityName(quality);
        SizeText = TranscriptionViewModel.FormatSize(WhisperModels.For(quality).Bytes);
        Refresh();
    }

    public TranscriptionQuality Quality { get; }

    /// <summary>«Rápida», «Media» o «Fiel».</summary>
    public string Name { get; }

    /// <summary>Lo que pesa la descarga, como «190 MB» o «1,08 GB».</summary>
    public string SizeText { get; }

    /// <summary>«Descargado» o «Sin descargar».</summary>
    public string StateText => IsInstalled ? Strings.TranscribeModelInstalled : Strings.TranscribeModelMissing;

    /// <summary>Pregunta antes de borrar y no se puede mientras el modelo está en uso.</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        _transcription.TryDeleteModel(Quality);
        Refresh();
    }

    private bool CanDelete => IsInstalled && !IsInUse;

    internal void Refresh()
    {
        IsInstalled = _transcription.Setup.IsModelInstalled(Quality);
        IsInUse = _transcription.IsModelInUse(Quality);
    }
}
