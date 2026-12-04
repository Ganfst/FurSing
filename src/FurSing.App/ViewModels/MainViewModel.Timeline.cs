using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.Core.Audio;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

/// <summary>Lo que la línea de tiempo necesita del proyecto, y lo que ella le pide.</summary>
public sealed partial class MainViewModel
{
    /// <summary>
    /// Cambia cada vez que cambian los tiempos de la letra (una marca, deshacer, limpiar, editar la
    /// letra, abrir un proyecto), para que la línea de tiempo se repinte.
    /// </summary>
    [ObservableProperty]
    private int _timingVersion;

    /// <summary>Posición que se oye, en milisegundos: donde va el cursor de la línea de tiempo.</summary>
    [ObservableProperty]
    private int _playheadMs;

    /// <summary>Las frases del proyecto. La línea de tiempo ajusta sus tiempos directamente.</summary>
    public IReadOnlyList<LyricLine> TimelineLines => _document.Project.Lines;

    /// <summary>Forma de onda del audio cargado.</summary>
    public Waveform? Waveform => _player.Waveform;

    /// <summary>Duración del audio cargado, en milisegundos; 0 sin audio.</summary>
    public int TimelineDurationMs => HasAudio ? LyricsTiming.ToMilliseconds(_player.Duration) : 0;

    /// <summary>Un clic en la línea de tiempo: lleva la reproducción a ese instante.</summary>
    internal void SeekFromTimeline(int positionMs)
    {
        if (!HasAudio || IsSyncing)
            return;

        // Pasa por el mismo camino que la barra de posición.
        PositionSeconds = Math.Clamp(positionMs, 0, TimelineDurationMs) / 1000.0;
    }

    /// <summary>La línea de tiempo terminó un ajuste: los tiempos del proyecto ya han cambiado.</summary>
    internal void OnTimelineEdited()
    {
        if (IsSyncing)
            return;

        _document.MarkDirty();
        Lyrics.RefreshStates(_document.Project.Lines);
        UpdateHighlight();
        RefreshSyncState();
    }

    /// <summary>Se cargó o se descargó un audio.</summary>
    private void NotifyAudioChanged()
    {
        OnPropertyChanged(nameof(Waveform));
        OnPropertyChanged(nameof(TimelineDurationMs));
        RefreshAudioLevel();
    }
}
