using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.App.Services;

/// <summary>Todo lo que tiene que ver con lo instalado para transcribir: el runtime, el programa y los modelos.</summary>
public interface ITranscriptionSetup
{
    /// <summary>Carpeta donde viven el programa y los modelos descargados.</summary>
    string Folder { get; }

    /// <summary>Está instalado el runtime de Visual C++ 2015–2022 (x64) que el programa necesita.</summary>
    bool IsRuntimeInstalled { get; }

    /// <summary>Ruta de <c>whisper-cli.exe</c>, o <c>null</c> si no está.</summary>
    string? FindEngine();

    bool IsModelInstalled(TranscriptionQuality quality);

    string ModelPath(TranscriptionQuality quality);

    /// <summary>Preajuste de tiempos por palabra que corresponde al modelo del nivel; va con el archivo del modelo, por eso lo da quien lo da.</summary>
    string DtwPreset(TranscriptionQuality quality);

    /// <summary>Descarga el programa. Verifica tamaño y SHA-256 y reanuda lo que quedó a medias; falla con <see cref="DownloadException"/>.</summary>
    Task InstallEngineAsync(IProgress<DownloadProgress>? progress, CancellationToken cancellationToken);

    /// <summary>Descarga el modelo del nivel. Verifica tamaño y SHA-256 y reanuda lo que quedó a medias; falla con <see cref="DownloadException"/>.</summary>
    Task InstallModelAsync(TranscriptionQuality quality, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken);

    /// <summary>Borra el modelo y su descarga a medias; <c>false</c> si no se pudo.</summary>
    bool DeleteModel(TranscriptionQuality quality);
}
