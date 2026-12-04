namespace FurSing.Core.Timing;

/// <summary>Recuento de palabras de la letra.</summary>
/// <param name="TotalWords">Número total de palabras.</param>
/// <param name="SyncedWords">Número de palabras sincronizadas (con inicio).</param>
public readonly record struct TimingStats(int TotalWords, int SyncedWords)
{
    /// <summary>Palabras sin sincronizar: <c>TotalWords - SyncedWords</c>.</summary>
    public int UnsyncedWords => TotalWords - SyncedWords;

    /// <summary><c>true</c> si hay palabras y todas están sincronizadas.</summary>
    public bool IsComplete => TotalWords > 0 && SyncedWords == TotalWords;
}
