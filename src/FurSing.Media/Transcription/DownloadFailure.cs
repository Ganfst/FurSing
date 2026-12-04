namespace FurSing.Media.Transcription;

/// <summary>Por qué falló una descarga o una instalación.</summary>
public enum DownloadFailure
{
    /// <summary>El servidor respondió con un error.</summary>
    Http,

    /// <summary>Se cortó la conexión o no hubo respuesta; la descarga parcial se conserva.</summary>
    Network,

    /// <summary>El archivo completo no tiene el tamaño esperado.</summary>
    WrongSize,

    /// <summary>El archivo completo no tiene el SHA-256 esperado.</summary>
    WrongHash,

    /// <summary>El zip no se puede leer o trae una ruta peligrosa.</summary>
    BadArchive,

    /// <summary>Falta un archivo que debía traer el zip.</summary>
    MissingFile,

    /// <summary>No se pudo escribir en el disco.</summary>
    Disk,

    /// <summary>Ya hay otra descarga en marcha hacia el mismo destino; la parte descargada no se toca.</summary>
    AlreadyDownloading,
}
