using FurSing.Core.Model;

namespace FurSing.Core.Lyrics;

/// <summary>Resultado de combinar una letra editada con los tiempos de la letra actual.</summary>
/// <param name="Lines">Frases nuevas con la estructura y el texto de la letra editada y los tiempos que se pudieron conservar.</param>
/// <param name="PreservedSyncedWords">Palabras que conservan los tiempos de una palabra sincronizada de la letra actual.</param>
/// <param name="LostSyncedWords">Palabras sincronizadas de la letra actual cuyos tiempos no se conservaron.</param>
/// <param name="IsUnchanged">La letra editada tiene las mismas frases, estrofas y palabras (texto exacto) que la actual.</param>
public sealed record LyricsMergeResult(List<LyricLine> Lines, int PreservedSyncedWords, int LostSyncedWords, bool IsUnchanged);
