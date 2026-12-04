using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Timing;
using FurSing.Media;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    public string PositionText => FormatTime(PositionSeconds);

    public string DurationText => FormatTime(DurationSeconds);

    /// <summary>El usuario empieza a arrastrar la barra de posición: se deja de seguir al reproductor.</summary>
    public void BeginScrub() => _isScrubbing = true;

    /// <summary>El usuario suelta la barra de posición: se salta al punto elegido.</summary>
    public void EndScrub()
    {
        if (!_isScrubbing)
            return;

        _isScrubbing = false;
        if (TrySeek(TimeSpan.FromSeconds(PositionSeconds)))
            OnUserSeek();
    }

    private bool CanTogglePlayback => HasAudio && !IsSyncing;

    [RelayCommand(CanExecute = nameof(CanTogglePlayback))]
    private void TogglePlayback()
    {
        if (_player.IsPlaying)
        {
            _player.Pause();
            SetPlaying(false);
            return;
        }

        try
        {
            _player.Play();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException)
        {
            // Abrir el dispositivo de salida falla por causas ajenas a la app (sin altavoces,
            // dispositivo en uso exclusivo...). NAudio las comunica como COMException o derivadas.
            _dialogs.ShowError(Strings.PlaybackFailed);
            return;
        }

        SetPlaying(true);
    }

    private void SetPlaying(bool playing)
    {
        IsPlaying = playing;

        if (playing)
        {
            // Al empezar a sonar la posición deja de ser una elección del usuario.
            _cursorPlacedWhilePaused = false;
            _positionTimer.Start();
        }
        else
        {
            _positionTimer.Stop();
            OnTick();
        }

        RefreshSyncState();
    }

    /// <summary>Lleva la barra y el reloj a la posición del reproductor, resalta la palabra que suena y vigila la sincronización.</summary>
    internal void OnTick()
    {
        if (_isScrubbing)
            return;

        var position = _player.Position;
        _isReadingPlayerPosition = true;
        PositionSeconds = position.TotalSeconds;
        _isReadingPlayerPosition = false;

        // Si el audio llegó a una palabra ya marcada, seguir sincronizando solo pisaría marcas.
        if (IsSyncing && _session is { } session
                      && session.HasPassedWindow(LyricsTiming.ToMilliseconds(position)))
        {
            StopSync(SyncStopReason.ReachedMarkedWord);
        }

        UpdateHighlight();
    }

    partial void OnPositionSecondsChanged(double value)
    {
        // Si el cambio no viene del reproductor, lo hizo el usuario con un clic en la barra o con
        // el teclado. Mientras arrastra no se salta: se espera a que suelte (EndScrub).
        if (_isReadingPlayerPosition || _isScrubbing)
            return;

        if (TrySeek(TimeSpan.FromSeconds(value)))
            OnUserSeek();
    }

    /// <summary>
    /// Salta a una posición. Si el audio estaba sonando, el salto lo detiene y lo reanuda, y el
    /// dispositivo de salida puede fallar justo entonces: en ese caso se avisa y devuelve <c>false</c>.
    /// </summary>
    private bool TrySeek(TimeSpan position)
    {
        try
        {
            _previewSmoothClock.Reset();
            _player.Position = position;
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException)
        {
            // El aviso sale cuando la sincronización ya está detenida.
            StopSync(SyncStopReason.PlaybackFailed);
            SetPlaying(false);
            _dialogs.ShowError(Strings.PlaybackFailed);
            return false;
        }
    }

    private void OnUserSeek()
    {
        if (!_player.IsPlaying)
            _cursorPlacedWhilePaused = true;

        UpdateHighlight();
        RefreshSyncState();
    }

    private void OnPlaybackEnded(object? sender, EventArgs e)
    {
        // Primero se cierra la sincronización: SetPlaying lee la posición final y podría
        // confundirlo con haber llegado a una palabra marcada.
        StopSync(SyncStopReason.AudioEnded);
        _cursorPlacedWhilePaused = false;
        SetPlaying(false);
    }

    private void OnPlaybackFailed(object? sender, PlaybackFailedEventArgs e)
    {
        StopSync(SyncStopReason.PlaybackFailed);
        SetPlaying(false);

        // El aviso sale cuando la sincronización ya está detenida.
        _dialogs.ShowError(Strings.PlaybackFailed);
    }

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
    }
}
