using FurSing.Media.Export;

namespace FurSing.App.Tests.Fakes;

/// <summary>Cómo termina la exportación falsa.</summary>
public enum FakeExportMode
{
    Succeed,
    Fail,
    WaitForCancellation,

    /// <summary>Lanza una excepción que no es <see cref="VideoExportException"/>.</summary>
    Throw,
}

/// <summary>
/// Exportador falso: nunca arranca ffmpeg. Guarda la petición, llama al escritor de fotogramas con los
/// índices pedidos y termina bien, con error o esperando a que se cancele.
/// </summary>
public sealed class FakeVideoExporter : IVideoExporter
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FakeExportMode Mode { get; set; } = FakeExportMode.Succeed;

    /// <summary>Índices de fotograma que se piden al escritor, en orden.</summary>
    public int[] FrameIndexes { get; set; } = [0];

    /// <summary>Valores de progreso que se notifican, en orden.</summary>
    public double[] ProgressValues { get; set; } = [0.5];

    /// <summary>El <see cref="IProgress{T}"/> recibido, para notificar fuera de la exportación (rezagado).</summary>
    public IProgress<double>? ProgressSink { get; private set; }

    public VideoExportRequest? Request { get; private set; }

    /// <summary>Copia de cada fotograma escrito, en el orden de <see cref="FrameIndexes"/>.</summary>
    public List<byte[]> Frames { get; } = [];

    /// <summary>Se completa cuando la exportación ya empezó (el escritor ya se ejecutó).</summary>
    public Task Started => _started.Task;

    public async Task ExportAsync(
        VideoExportRequest request, FrameWriter writeFrame, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Request = request;
        ProgressSink = progress;

        // Como el exportador real: los fotogramas se escriben en un hilo del grupo, no en el de la interfaz.
        await Task.Run(() =>
        {
            var buffer = new byte[request.Width * request.Height * 4];
            foreach (var index in FrameIndexes)
            {
                writeFrame(index, buffer);
                Frames.Add((byte[])buffer.Clone());
            }
        }, CancellationToken.None);

        foreach (var value in ProgressValues)
            progress?.Report(value);
        _started.TrySetResult();

        switch (Mode)
        {
            case FakeExportMode.Fail:
                throw new VideoExportException("ffmpeg falló", "Detalle técnico de ffmpeg");
            case FakeExportMode.WaitForCancellation:
                await Task.Delay(Timeout.Infinite, cancellationToken);
                break;
            case FakeExportMode.Throw:
                throw new InvalidOperationException("Fallo inesperado al dibujar");
            default:
                // Solo un éxito deja algo en la ruta final; un fallo o una cancelación no escriben nada.
                await File.WriteAllBytesAsync(request.OutputPath, [1], CancellationToken.None);
                break;
        }
    }
}
