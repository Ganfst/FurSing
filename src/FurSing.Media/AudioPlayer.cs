using FurSing.Core.Audio;
using NAudio.Wave;

namespace FurSing.Media;

/// <summary>
/// Reproduce el audio del proyecto por el dispositivo de salida predeterminado (WASAPI).
/// Salvo <see cref="LoadAsync"/>, que decodifica en segundo plano, todos los miembros se usan desde
/// el hilo que creó el reproductor, y en ese hilo se lanzan sus eventos.
/// </summary>
public sealed class AudioPlayer : IAudioPlayer
{
    private const int LatencyMs = 100;

    // El audio se decodifica entero a memoria al cargarlo. Así saltar a cualquier punto es exacto a la
    // muestra y la posición no depende de cómo busque el decodificador dentro de un MP3.
    private RawSourceWaveStream? _audio;
    private WasapiPlayer? _output;

    // Posición del audio en la que el reloj del dispositivo empezó a contar desde cero.
    private TimeSpan _clockOrigin;
    private bool _disposed;

    /// <summary>La reproducción llegó al final del audio. La posición ya ha vuelto al inicio.</summary>
    public event EventHandler? PlaybackEnded;

    /// <summary>El dispositivo de salida falló durante la reproducción (por ejemplo, se desconectó).</summary>
    public event EventHandler<PlaybackFailedEventArgs>? PlaybackFailed;

    public bool HasAudio => _audio is not null;

    /// <summary>Forma de onda del audio cargado, calculada al decodificarlo; <c>null</c> si no hay audio.</summary>
    public Waveform? Waveform { get; private set; }

    public TimeSpan Duration => _audio?.TotalTime ?? TimeSpan.Zero;

    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;

    /// <summary>
    /// Posición de lo que se está oyendo. Mientras suena se calcula con el reloj del dispositivo de
    /// audio, no con lo que ya se ha leído del archivo, que va por delante lo que dure el búfer.
    /// </summary>
    public TimeSpan Position
    {
        get
        {
            if (_audio is null)
                return TimeSpan.Zero;

            if (_output is null || _output.PlaybackState == PlaybackState.Stopped)
                return _audio.CurrentTime;

            var played = (double)_output.GetPosition() / _output.OutputWaveFormat.AverageBytesPerSecond;
            var position = _clockOrigin + TimeSpan.FromSeconds(played);
            return position < Duration ? position : Duration;
        }
        set => Seek(value);
    }

    /// <summary>
    /// Decodifica el archivo y lo deja listo para reproducir. Si falla, se conserva el audio anterior.
    /// </summary>
    public async Task LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var (audio, waveform) = await Task.Run(() => Decode(path, cancellationToken), cancellationToken);

        if (_disposed)
        {
            audio.Dispose();
            return;
        }

        // La cancelación puede llegar justo después de terminar la decodificación: una carga
        // cancelada nunca debe sustituir al audio actual.
        if (cancellationToken.IsCancellationRequested)
        {
            audio.Dispose();
            throw new OperationCanceledException(cancellationToken);
        }

        Unload();
        _audio = audio;
        Waveform = waveform;
    }

    public void Play()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_audio is null)
            return;

        _output ??= CreateOutput(_audio);

        if (_output.PlaybackState == PlaybackState.Stopped)
        {
            if (_audio.Position >= _audio.Length)
                _audio.Position = 0;

            // Tras una parada el reloj del dispositivo vuelve a cero.
            _clockOrigin = _audio.CurrentTime;
        }

        _output.Play();
    }

    public void Pause() => _output?.Pause();

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Unload();
    }

    private void Seek(TimeSpan target)
    {
        if (_audio is null)
            return;

        var bytes = (long)(Math.Clamp(target.TotalSeconds, 0, Duration.TotalSeconds) * _audio.WaveFormat.AverageBytesPerSecond);
        var position = Math.Min(bytes - (bytes % _audio.WaveFormat.BlockAlign), _audio.Length);

        if (IsPlaying && position < _audio.Length)
        {
            // Hay que seguir sonando desde el punto nuevo. Se descarta la salida y se crea otra:
            // reutilizarla dejaría en cola el aviso de parada de la reproducción anterior y, si el
            // punto nuevo queda tan cerca del final que el búfer lo lee entero de una vez, ese
            // aviso se tomaría por haber llegado al final con el audio todavía sonando.
            DisposeOutput();
            _audio.Position = position;
            Play();
            return;
        }

        // Detener descarta lo que quedaba en el búfer del dispositivo; sin esto se seguiría oyendo
        // un instante el punto anterior. Saltar al final equivale a haber llegado a él: no se
        // reanuda, y OnPlaybackStopped lo trata como fin del audio.
        _output?.Stop();
        _audio.Position = position;
    }

    private WasapiPlayer CreateOutput(IWaveProvider audio)
    {
        var output = new WasapiPlayerBuilder().WithLatency(LatencyMs).Build();
        try
        {
            output.Init(audio);
        }
        catch
        {
            output.Dispose();
            throw;
        }

        output.PlaybackStopped += OnPlaybackStopped;
        return output;
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        // El evento llega encolado: puede ser de una salida que ya se descartó.
        if (!ReferenceEquals(sender, _output) || _audio is null)
            return;

        if (e.Exception is not null)
        {
            // La siguiente reproducción crea una salida nueva, quizá sobre otro dispositivo.
            DisposeOutput();
            PlaybackFailed?.Invoke(this, new PlaybackFailedEventArgs(e.Exception));
            return;
        }

        // Las paradas para saltar de punto también pasan por aquí, pero con el audio ya recolocado.
        // Solo es el final si no queda nada por leer.
        if (_audio.Position >= _audio.Length)
        {
            _audio.Position = 0;
            PlaybackEnded?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Detiene la reproducción y libera la salida y el audio. Es seguro llamarlo sin audio cargado.</summary>
    public void Unload()
    {
        DisposeOutput();
        _audio?.Dispose();
        _audio = null;
        Waveform = null;
        _clockOrigin = TimeSpan.Zero;
    }

    private void DisposeOutput()
    {
        if (_output is null)
            return;

        _output.PlaybackStopped -= OnPlaybackStopped;
        _output.Dispose();
        _output = null;
    }

    private static (RawSourceWaveStream Audio, Waveform Waveform) Decode(string path, CancellationToken cancellationToken)
    {
        using var reader = new MediaFoundationReader(path);
        var format = reader.WaveFormat;

        var pcm = new MemoryStream();
        var chunk = new byte[format.AverageBytesPerSecond];
        int read;
        while ((read = reader.Read(chunk, 0, chunk.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pcm.Write(chunk, 0, read);
        }

        if (pcm.Length == 0)
            throw new InvalidDataException("El archivo no contiene audio.");

        var length = checked((int)pcm.Length);
        cancellationToken.ThrowIfCancellationRequested();

        // La forma de onda sale de los mismos datos que se reproducen, y se calcula aquí, en
        // segundo plano, para no parar la interfaz. Un formato que no se sepa leer la deja vacía.
        var standard = format is WaveFormatExtensible extensible ? extensible.ToStandardWaveFormat() : format;
        var waveform = standard.Encoding is WaveFormatEncoding.Pcm or WaveFormatEncoding.IeeeFloat
            ? Waveform.FromPcm(
                pcm.GetBuffer().AsSpan(0, length),
                format.SampleRate,
                format.Channels,
                format.BitsPerSample,
                isFloat: standard.Encoding == WaveFormatEncoding.IeeeFloat)
            : new Waveform([], Waveform.DefaultBucketMs);

        return (new RawSourceWaveStream(pcm.GetBuffer(), 0, length, format), waveform);
    }
}
