using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.Services;

/// <summary>Una instalación vacía: no hay nada instalado ni se puede instalar. Es lo que usa un viewmodel al que nadie dio otra.</summary>
public sealed class NullTranscriptionSetup : ITranscriptionSetup
{
    public string Folder => "";

    public bool IsRuntimeInstalled => false;

    public string? FindEngine() => null;

    public bool IsModelInstalled(TranscriptionQuality quality) => false;

    public string ModelPath(TranscriptionQuality quality) => "";

    public string DtwPreset(TranscriptionQuality quality) => WhisperModels.For(quality).DtwPreset;

    public Task InstallEngineAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
        Task.FromException(new DownloadException(DownloadFailure.Network, "No hay instalador."));

    public Task InstallModelAsync(TranscriptionQuality quality, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
        Task.FromException(new DownloadException(DownloadFailure.Network, "No hay instalador."));

    public bool DeleteModel(TranscriptionQuality quality) => false;
}
