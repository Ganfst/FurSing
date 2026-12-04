namespace FurSing.Core.Timing;

/// <summary>Resultado de intentar marcar la siguiente palabra.</summary>
public enum MarkOutcome
{
    /// <summary>La marca se aplicó.</summary>
    Accepted,

    /// <summary>No queda ninguna palabra sin sincronizar.</summary>
    NothingToMark,

    /// <summary>Entre la palabra anterior y la siguiente sincronizada no cabe una palabra.</summary>
    NoRoom,

    /// <summary>La marca llega demasiado pronto respecto a la palabra anterior (o a la guarda de reanudación).</summary>
    TooCloseToPrevious,

    /// <summary>La marca llega demasiado tarde: la siguiente palabra sincronizada ya está muy cerca.</summary>
    TooCloseToNext,

    /// <summary>La marca queda demasiado cerca del final del audio o más allá.</summary>
    PastAudioEnd,
}
