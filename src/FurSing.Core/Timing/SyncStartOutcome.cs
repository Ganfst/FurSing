namespace FurSing.Core.Timing;

/// <summary>Resultado de planificar el inicio de una pasada de sincronización.</summary>
public enum SyncStartOutcome
{
    /// <summary>Se puede empezar.</summary>
    Ready,

    /// <summary>No queda ninguna palabra sin sincronizar.</summary>
    NothingToMark,

    /// <summary>Entre la palabra anterior y la siguiente sincronizada no cabe una palabra.</summary>
    NoRoom,

    /// <summary>La siguiente palabra ya no cabe antes del final del audio.</summary>
    PastAudioEnd,
}
