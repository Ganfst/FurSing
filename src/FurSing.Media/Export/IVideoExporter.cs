namespace FurSing.Media.Export;

/// <summary>Genera un video MP4 a partir de fotogramas dibujados y un archivo de audio.</summary>
public interface IVideoExporter
{
    /// <summary>
    /// Ejecuta la exportación. El progreso va de 0 a 1. Al cancelar se borra el archivo parcial y se
    /// lanza <see cref="OperationCanceledException"/>.
    /// </summary>
    Task ExportAsync(VideoExportRequest request, FrameWriter writeFrame, IProgress<double>? progress, CancellationToken cancellationToken);
}
