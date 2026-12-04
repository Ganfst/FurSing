using System.Net.Http;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.Services;

/// <summary>
/// Lo instalado de verdad, sobre los tipos de Media. Solo se conecta a la red al instalar algo, con un
/// único cliente HTTP que no envía nada del usuario ni de la canción.
/// </summary>
public sealed class TranscriptionSetup : ITranscriptionSetup, IDisposable
{
    private readonly Lazy<HttpClient> _client = new(() => new HttpClient { Timeout = Timeout.InfiniteTimeSpan });
    private readonly WhisperModelStore _models;

    public TranscriptionSetup(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        Folder = folder;
        _models = new WhisperModelStore(folder);
    }

    public string Folder { get; }

    public bool IsRuntimeInstalled => VisualCppRuntime.IsInstalled();

    public string? FindEngine() =>
        WhisperLocator.Find(AppContext.BaseDirectory, Folder, Environment.GetEnvironmentVariable("PATH"));

    public bool IsModelInstalled(TranscriptionQuality quality) => _models.IsInstalled(quality);

    public string ModelPath(TranscriptionQuality quality) => _models.PathOf(quality);

    public string DtwPreset(TranscriptionQuality quality) => WhisperModels.For(quality).DtwPreset;

    public Task InstallEngineAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
        WhisperInstaller.InstallEngineAsync(_client.Value, Folder, progress, cancellationToken);

    public Task InstallModelAsync(TranscriptionQuality quality, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
        WhisperInstaller.InstallModelAsync(_client.Value, Folder, quality, progress, cancellationToken);

    public bool DeleteModel(TranscriptionQuality quality) => _models.Delete(quality);

    public void Dispose()
    {
        if (_client.IsValueCreated)
            _client.Value.Dispose();
    }
}
