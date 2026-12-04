using FurSing.Core.Audio;
using FurSing.Media;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Reproductor falso. Por defecto <see cref="LoadAsync"/> termina enseguida; con <see cref="Hold"/>
/// se queda pendiente hasta que el test lo complete o lo cancele.
/// </summary>
public sealed class FakeAudioPlayer : IAudioPlayer
{
    private TaskCompletionSource? _pending;
    private TaskCompletionSource? _inFlight;

    /// <summary>La carga retenida ignora la cancelación y termina con éxito igualmente.</summary>
    public bool IgnoreCancellation { get; set; }

    /// <summary>Hay una carga retenida en curso.</summary>
    public bool HasLoadInFlight => _inFlight is not null;

    public List<string> LoadRequests { get; } = [];

    public List<string> Calls { get; } = [];

    /// <summary>Si no es <c>null</c>, la carga lanza esta excepción.</summary>
    public Exception? LoadException { get; set; }

    /// <summary>Excepciones para las próximas cargas, una por carga; <c>null</c> es una carga correcta.</summary>
    public Queue<Exception?> NextLoadExceptions { get; } = new();

    /// <summary>Duración que tendrá el audio tras una carga correcta.</summary>
    public TimeSpan NextLoadDuration { get; set; } = TimeSpan.FromSeconds(60);

    public bool IsDisposed { get; private set; }

    public bool HasAudio { get; private set; }

    /// <summary>Forma de onda que tendrá el audio tras una carga correcta.</summary>
    public Waveform NextLoadWaveform { get; set; } = new([0.2f, 0.8f, 0.4f], Waveform.DefaultBucketMs);

    public Waveform? Waveform { get; private set; }

    public TimeSpan Duration { get; set; }

    public bool IsPlaying { get; private set; }

    public List<TimeSpan> PositionSets { get; } = [];

    private TimeSpan _position;

    /// <summary>Si no es <c>null</c>, asignar <see cref="Position"/> lanza esta excepción y no cambia la posición.</summary>
    public Exception? PositionException { get; set; }

    public TimeSpan Position
    {
        get => _position;
        set
        {
            if (PositionException is { } exception)
                throw exception;

            _position = value;
            PositionSets.Add(value);
            Calls.Add("SetPosition");
        }
    }

    public event EventHandler? PlaybackEnded;

    public event EventHandler<PlaybackFailedEventArgs>? PlaybackFailed;

    /// <summary>Las próximas cargas se quedan pendientes hasta <see cref="CompleteLoad"/>.</summary>
    public void Hold() => _pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Termina con éxito la carga retenida que esté en curso.</summary>
    public void CompleteLoad()
    {
        var pending = _inFlight ?? throw new InvalidOperationException("No hay una carga en curso.");
        pending.TrySetResult();
    }

    public async Task LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        LoadRequests.Add(path);
        Calls.Add("Load");

        if (_pending is { } pending)
        {
            _pending = null;
            _inFlight = pending;
            await using var registration = cancellationToken.Register(() =>
            {
                if (!IgnoreCancellation)
                    pending.TrySetCanceled(cancellationToken);
            });
            try
            {
                await pending.Task;
            }
            finally
            {
                _inFlight = null;
            }
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (NextLoadExceptions.Count > 0 && NextLoadExceptions.Dequeue() is { } queued)
            throw queued;

        if (LoadException is { } exception)
            throw exception;

        // Como el reproductor real: cargar un audio descarga el anterior, así que deja de sonar.
        HasAudio = true;
        IsPlaying = false;
        Duration = NextLoadDuration;
        Waveform = NextLoadWaveform;
        _position = TimeSpan.Zero;
    }

    /// <summary>Si no es <c>null</c>, <see cref="Play"/> lanza esta excepción.</summary>
    public Exception? PlayException { get; set; }

    public void Play()
    {
        Calls.Add("Play");

        // Como el reproductor real: sin audio no hace nada.
        if (!HasAudio)
            return;

        if (PlayException is { } exception)
            throw exception;

        IsPlaying = true;
    }

    public void Pause()
    {
        Calls.Add("Pause");
        IsPlaying = false;
    }

    public void Unload()
    {
        Calls.Add("Unload");
        HasAudio = false;
        IsPlaying = false;
        Duration = TimeSpan.Zero;
        Waveform = null;
        _position = TimeSpan.Zero;
    }

    public void RaisePlaybackEnded()
    {
        // Como el reproductor real: al terminar, el audio vuelve al principio.
        IsPlaying = false;
        _position = TimeSpan.Zero;
        PlaybackEnded?.Invoke(this, EventArgs.Empty);
    }

    public void RaisePlaybackFailed()
    {
        IsPlaying = false;
        PlaybackFailed?.Invoke(this, new PlaybackFailedEventArgs(new InvalidOperationException("fallo simulado")));
    }

    public void Dispose() => IsDisposed = true;
}
