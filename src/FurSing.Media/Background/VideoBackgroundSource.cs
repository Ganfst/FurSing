using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.Media.Background;

/// <summary>
/// Fondo de video en bucle. Un proceso ffmpeg sin ventana decodifica el video a fotogramas BGRA del tamaño del cuadro
/// y un hilo los va guardando; <see cref="Draw"/> toma el que toca. Si el fotograma aún no llegó devuelve
/// <c>false</c> sin esperar más que un instante, salvo en el modo de exportación, donde espera el fotograma exacto
/// para que el video exportado no tenga huecos. Un archivo que no es un video o un ffmpeg que falla dejan
/// <see cref="Draw"/> devolviendo <c>false</c>, nunca lanzan.
/// </summary>
public sealed class VideoBackgroundSource : IBackgroundSource
{
    // Un salto hacia delante mayor que esto reinicia el proceso en lugar de descartar fotogramas uno a uno.
    private const int RestartAheadMs = 2000;

    // Hacia atrás se tolera un par de fotogramas de jitter del reloj del audio sin reiniciar nada.
    private const int BackwardTolerance = 2;

    private static readonly TimeSpan PreviewWait = TimeSpan.FromMilliseconds(10);

    private readonly string _ffmpegPath;
    private readonly string _videoPath;
    private readonly int _width;
    private readonly int _height;
    private readonly int _framesPerSecond;
    private readonly bool _exportMode;
    private readonly Task<int> _duration;
    private readonly object _gate = new();
    private volatile bool _disposing;
    private bool _unusable;
    // Se lee sin el cerrojo en Dispose para poder despertar a un Draw que espera dentro de él.
    private volatile VideoFrameSession? _session;
    private SKImage? _image;
    private long _shownFrame = -1;
    private volatile bool _showsStaleFrame;

    public VideoBackgroundSource(string ffmpegPath, string videoPath, int width, int height, int framesPerSecond, bool exportMode = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(ffmpegPath);
        ArgumentException.ThrowIfNullOrEmpty(videoPath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(framesPerSecond);

        _ffmpegPath = ffmpegPath;
        _videoPath = videoPath;
        _width = width;
        _height = height;
        _framesPerSecond = framesPerSecond;
        _exportMode = exportMode;
        _duration = Task.Run(() => VideoDurationProbe.ReadDurationMs(ffmpegPath, videoPath));
    }

    /// <summary>Identificador del proceso ffmpeg en marcha, o <c>null</c> si no hay; sirve para comprobar que se cierra.</summary>
    public int? ProcessId => _session?.ProcessId;

    /// <summary>
    /// El último <see cref="Draw"/> dibujó el fotograma de una posición anterior porque el de la posición pedida aún no
    /// llegó. Quien muestra el fondo parado lo usa para volver a pintar cuando llegue.
    /// </summary>
    public bool ShowsStaleFrame => _showsStaleFrame;

    public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        lock (_gate)
        {
            if (_disposing || _unusable)
                return false;

            // En la vista previa, mientras llega el fotograma nuevo se sigue viendo el último entregado: volver al
            // degradado entre fotograma y fotograma parpadea. La exportación no puede mostrar un fotograma ajeno.
            var ready = Acquire(Math.Max(0, timeMs));
            _showsStaleFrame = !ready && !_exportMode && _image is not null;
            if (_unusable || (!ready && _exportMode) || _image is null)
                return false;

            BackgroundCover.Draw(canvas, _image, width, height);
            return true;
        }
    }

    public void Dispose()
    {
        _disposing = true;

        // Quien espera un fotograma en modo de exportación suelta el cerrojo en cuanto ve esta señal.
        _session?.Signal();
        lock (_gate)
        {
            _session?.Stop();
            _session = null;
            _image?.Dispose();
            _image = null;
        }
    }

    // Deja en _image el fotograma de timeMs; false si todavía no está o no hay manera de tenerlo.
    private bool Acquire(int timeMs)
    {
        if (_session is null || NeedsRestart(timeMs))
        {
            if (!Restart(timeMs))
                return false;
        }

        var session = _session!;
        var index = FrameIndex(session, timeMs);
        if (_image is not null && index <= _shownFrame)
            return true;

        var result = session.Take(index, _exportMode, PreviewWait, out var data);
        if (result == VideoFrameTake.Ended)
        {
            _unusable = !_disposing;
            return false;
        }

        if (result == VideoFrameTake.NotReady || data is null)
            return false;

        try
        {
            var info = new SKImageInfo(_width, _height, SKColorType.Bgra8888, SKAlphaType.Premul);
            var image = SKImage.FromPixelCopy(info, data.AsSpan(0, session.FrameBytes));
            _image?.Dispose();
            _image = image;
            _shownFrame = index;
            return true;
        }
        finally
        {
            VideoFrameSession.Return(data);
        }
    }

    // El exportador pide n × 1000 / fps truncado a milisegundos, que queda hasta 1 ms antes del inicio del fotograma n;
    // el milisegundo de más evita tomar el fotograma anterior sin mover los instantes del medio de cada fotograma.
    private long FrameIndex(VideoFrameSession session, int timeMs) =>
        Math.Max(0L, FrameAt(timeMs - session.StartMs));

    private long FrameAt(int elapsedMs) => (elapsedMs + 1L) * _framesPerSecond / 1000;

    private bool NeedsRestart(int timeMs)
    {
        var session = _session!;
        if (timeMs < session.StartMs)
            return true;

        var index = FrameIndex(session, timeMs);
        var shown = Math.Max(0L, _shownFrame);
        return index < _shownFrame - BackwardTolerance || index - shown > (long)RestartAheadMs * _framesPerSecond / 1000;
    }

    private bool Restart(int timeMs)
    {
        // La posición de arranque depende de la duración; en la vista previa no se espera a que se lea.
        if (!_exportMode && !_duration.IsCompleted)
            return false;

        var durationMs = _duration.GetAwaiter().GetResult();
        _session?.Stop();
        _session = null;
        _shownFrame = -1;

        // La vista previa conserva el último fotograma hasta que llegue el de la posición nueva.
        if (_exportMode)
        {
            _image?.Dispose();
            _image = null;
        }

        if (_disposing)
            return false;

        // ffmpeg entrega desde el primer fotograma que empieza en la posición pedida o después: se pide el inicio del
        // fotograma que contiene el instante, para que el primero que llegue sea el que toca.
        var positionMs = durationMs > 0 ? timeMs % durationMs : 0;
        var firstFrame = FrameAt(positionMs);
        var seekMs = (int)(firstFrame * 1000 / _framesPerSecond);
        var arguments = VideoBackgroundArguments.Build(_videoPath, _width, _height, _framesPerSecond, seekMs);
        _session = VideoFrameSession.Start(_ffmpegPath, arguments, checked(_width * _height * 4), timeMs - (positionMs - seekMs));
        if (_session is null)
            _unusable = true;

        return _session is not null;
    }
}
