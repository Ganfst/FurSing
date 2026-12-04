namespace FurSing.Core.Timing;

/// <summary>Plan de inicio de una pasada de sincronización.</summary>
/// <param name="Outcome">Si se puede empezar y, si no, por qué.</param>
/// <param name="Word">La siguiente palabra a marcar; <c>null</c> si no queda ninguna.</param>
/// <param name="StartMs">Posición del audio desde la que reproducir; 0 si <paramref name="Outcome"/> no es <see cref="SyncStartOutcome.Ready"/>.</param>
public readonly record struct SyncStartPlan(SyncStartOutcome Outcome, WordRef? Word, int StartMs);
