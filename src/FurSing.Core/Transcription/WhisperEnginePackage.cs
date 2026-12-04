namespace FurSing.Core.Transcription;

/// <summary>El paquete del programa de reconocimiento y los archivos que se conservan de él.</summary>
/// <param name="Tag">Etiqueta de la versión; también nombra la carpeta donde se instala.</param>
/// <param name="ArchiveFolder">Carpeta dentro del zip donde están los archivos, con barra final.</param>
/// <param name="Files">Nombres exactos de los archivos que se extraen.</param>
public sealed record WhisperEnginePackage(string Tag, string FileName, string Url, long Bytes, string Sha256, string ArchiveFolder, IReadOnlyList<string> Files);
