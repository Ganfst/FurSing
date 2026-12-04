namespace FurSing.App.ViewModels;

/// <summary>Por qué terminó una pasada de sincronización.</summary>
public enum SyncStopReason
{
    /// <summary>El usuario pulsó Esc o el botón Detener.</summary>
    UserStopped,

    /// <summary>Se marcó la última palabra que faltaba; el audio sigue sonando.</summary>
    Completed,

    /// <summary>El audio terminó.</summary>
    AudioEnded,

    /// <summary>El audio llegó a una palabra que ya estaba marcada.</summary>
    ReachedMarkedWord,

    /// <summary>La ventana dejó de estar activa.</summary>
    WindowDeactivated,

    /// <summary>La reproducción falló.</summary>
    PlaybackFailed,

    /// <summary>Se cierra la ventana.</summary>
    Closing,

    /// <summary>Se detiene sin avisar: se va a reiniciar la sesión.</summary>
    Silent,
}
