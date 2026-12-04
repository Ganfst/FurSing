using FurSing.App.Services;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.Tests.Fakes;

/// <summary>Lo instalado, falso: no toca el disco ni la red. Por defecto está todo instalado.</summary>
public sealed class FakeTranscriptionSetup : ITranscriptionSetup
{
    public FakeTranscriptionSetup(string folder) => Folder = folder;

    public string Folder { get; }

    public bool IsRuntimeInstalled { get; set; } = true;

    public bool EngineInstalled { get; set; } = true;

    public HashSet<TranscriptionQuality> InstalledModels { get; } = [.. Enum.GetValues<TranscriptionQuality>()];

    public List<string> Installed { get; } = [];

    public List<TranscriptionQuality> Deleted { get; } = [];

    public bool DeleteSucceeds { get; set; } = true;

    /// <summary>Se ejecuta al «descargar»; puede informar del avance, esperar o fallar. Sin él, la descarga termina en el acto.</summary>
    public Func<string, IProgress<DownloadProgress>?, CancellationToken, Task>? OnInstall { get; set; }

    public string? FindEngine() => EngineInstalled ? Path.Combine(Folder, "engine", "whisper-cli.exe") : null;

    public bool IsModelInstalled(TranscriptionQuality quality) => InstalledModels.Contains(quality);

    public string ModelPath(TranscriptionQuality quality) => Path.Combine(Folder, "models", WhisperModels.For(quality).FileName);

    /// <summary>Lo que se pide al programa; una prueba lo cambia cuando sustituye el modelo por otro.</summary>
    public Func<TranscriptionQuality, string> DtwPresetOf { get; set; } = quality => WhisperModels.For(quality).DtwPreset;

    public string DtwPreset(TranscriptionQuality quality) => DtwPresetOf(quality);

    public async Task InstallEngineAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        Installed.Add("engine");
        if (OnInstall is { } handler)
            await handler("engine", progress, cancellationToken);

        EngineInstalled = true;
    }

    public async Task InstallModelAsync(TranscriptionQuality quality, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        Installed.Add("model:" + quality);
        if (OnInstall is { } handler)
            await handler("model", progress, cancellationToken);

        InstalledModels.Add(quality);
    }

    public bool DeleteModel(TranscriptionQuality quality)
    {
        Deleted.Add(quality);
        if (DeleteSucceeds)
            InstalledModels.Remove(quality);

        return DeleteSucceeds;
    }
}
