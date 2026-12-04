namespace FurSing.Core.Timing;

/// <summary>Resultado de deshacer la última marca.</summary>
/// <param name="Word">La palabra que vuelve a quedar sin sincronizar.</param>
/// <param name="RewindToMs">Posición del audio a la que volver: 2 s antes del inicio que tenía la palabra, nunca negativa.</param>
public readonly record struct SyncUndo(WordRef Word, int RewindToMs);
