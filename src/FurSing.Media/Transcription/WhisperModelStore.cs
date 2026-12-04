using FurSing.Core.Transcription;

namespace FurSing.Media.Transcription;

/// <summary>Los modelos descargados en la carpeta local.</summary>
public sealed class WhisperModelStore
{
    private readonly string _folder;
    private readonly IReadOnlyList<WhisperModel> _models;

    /// <param name="models">Solo para pruebas; por defecto los tres modelos reales.</param>
    public WhisperModelStore(string localFolder, IReadOnlyList<WhisperModel>? models = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(localFolder);
        _folder = Path.Combine(localFolder, "models");
        _models = models ?? WhisperModels.All;
    }

    public string PathOf(TranscriptionQuality quality) => Path.Combine(_folder, Model(quality).FileName);

    /// <summary>El archivo existe y tiene el tamaño esperado (el hash se comprobó al descargarlo).</summary>
    public bool IsInstalled(TranscriptionQuality quality)
    {
        try
        {
            var info = new FileInfo(PathOf(quality));
            return info.Exists && info.Length == Model(quality).Bytes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Borra el modelo y su descarga a medias; <c>false</c> si no se pudo.</summary>
    public bool Delete(TranscriptionQuality quality)
    {
        var path = PathOf(quality);
        try
        {
            File.Delete(path);
            File.Delete(path + ".part");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Bytes que ocupan los modelos completos.</summary>
    public long InstalledBytes => _models.Where(model => IsInstalled(model.Quality)).Sum(model => model.Bytes);

    private WhisperModel Model(TranscriptionQuality quality) =>
        _models.FirstOrDefault(model => model.Quality == quality)
        ?? throw new ArgumentOutOfRangeException(nameof(quality), quality, null);
}
