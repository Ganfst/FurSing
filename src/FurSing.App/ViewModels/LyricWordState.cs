namespace FurSing.App.ViewModels;

/// <summary>Estado visual de una palabra de la letra.</summary>
public enum LyricWordState
{
    /// <summary>Sin sincronizar.</summary>
    Pending,

    /// <summary>Sincronizada.</summary>
    Synced,

    /// <summary>Es la que suena ahora.</summary>
    Singing,

    /// <summary>Es la siguiente que hay que marcar.</summary>
    Next,
}
