using FurSing.Core.Audio;

namespace FurSing.Media;

/// <summary>
/// Reproductor del audio del proyecto. Todos los miembros, salvo la decodificación que hace
/// <see cref="LoadAsync"/>, se usan desde el hilo que lo creó, y en ese hilo se lanzan sus eventos.
/// </summary>
public interface IAudioPlayer : IDisposable
{
    /// <summary>La reproducción llegó al final del audio. La posición ya ha vuelto al inicio.</summary>
    event EventHandler? PlaybackEnded;

    /// <summary>El dispositivo de salida falló durante la reproducción.</summary>
    event EventHandler<PlaybackFailedEventArgs>? PlaybackFailed;

    bool HasAudio { get; }

    /// <summary>Forma de onda del audio cargado; <c>null</c> si no hay audio.</summary>
    Waveform? Waveform { get; }

    TimeSpan Duration { get; }

    bool IsPlaying { get; }

    TimeSpan Position { get; set; }

    /// <summary>Decodifica el archivo y lo deja listo. Si falla o se cancela, se conserva el audio anterior.</summary>
    Task LoadAsync(string path, CancellationToken cancellationToken = default);

    void Play();

    void Pause();

    /// <summary>Detiene la reproducción y libera la salida y el audio. No hace nada si no hay audio.</summary>
    void Unload();
}
