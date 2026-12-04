using FurSing.Core.Model;

namespace FurSing.Core.Timing;

/// <summary>
/// Ajuste fino de los tiempos ya marcados: lo que hace la línea de tiempo al arrastrar. Todas las
/// operaciones parten de una letra en forma normal (ver <see cref="LyricsTiming"/>) y la dejan en
/// forma normal: un movimiento se detiene en las palabras vecinas, que nunca se solapan ni cambian
/// de orden. Ninguna toca palabras sin sincronizar.
/// </summary>
/// <remarks>
/// Dentro de una frase, el fin de una palabra suele ser el inicio de la siguiente. Ese borde
/// compartido se mueve como uno solo cuando se mueve el inicio de la palabra de la derecha: el fin
/// de la anterior lo acompaña. Entre frases distintas el fin de la anterior solo se recorta.
/// </remarks>
public static class TimingEdit
{
    /// <summary>
    /// Mueve el inicio de una palabra (su borde izquierdo) sin tocar su fin. Límites: 50 ms después
    /// del inicio de la palabra sincronizada anterior y 50 ms antes de su propio fin. Devuelve el
    /// inicio que queda.
    /// </summary>
    public static int MoveStart(IReadOnlyList<LyricLine> lines, WordRef word, int startMs)
    {
        var target = RequireSynced(lines, word);
        var oldStart = target.StartMs!.Value;
        var previousRef = LyricsTiming.GetSyncedNeighbours(lines, word).Previous;

        long lo = LowestStart(lines, previousRef);
        long hi = (long)target.EndMs!.Value - TimingRules.MinWordMs;
        var start = (int)Math.Clamp(startMs, lo, Math.Max(lo, hi));

        target.StartMs = start;
        FollowBoundary(lines, previousRef, word, oldStart, start);
        return start;
    }

    /// <summary>
    /// Mueve el fin de una palabra (su borde derecho) sin tocar su inicio ni la palabra siguiente.
    /// Límites: 50 ms después de su inicio y el inicio de la siguiente palabra sincronizada (o el
    /// final del audio). Devuelve el fin que queda.
    /// </summary>
    /// <param name="durationMs">Duración del audio; 0 si no se conoce.</param>
    public static int MoveEnd(IReadOnlyList<LyricLine> lines, WordRef word, int endMs, int durationMs)
    {
        var target = RequireSynced(lines, word);
        var nextRef = LyricsTiming.GetSyncedNeighbours(lines, word).Next;

        long lo = (long)target.StartMs!.Value + TimingRules.MinWordMs;
        long hi = HighestEnd(lines, nextRef, durationMs, target.EndMs!.Value);
        var end = (int)Math.Clamp(endMs, lo, Math.Max(lo, hi));

        target.EndMs = end;
        return end;
    }

    /// <summary>
    /// Desplaza una palabra entera conservando su duración. Se detiene 50 ms después del inicio de la
    /// palabra sincronizada anterior y en el inicio de la siguiente. Devuelve el desplazamiento aplicado.
    /// </summary>
    /// <param name="durationMs">Duración del audio; 0 si no se conoce.</param>
    public static int ShiftWord(IReadOnlyList<LyricLine> lines, WordRef word, int deltaMs, int durationMs)
    {
        var target = RequireSynced(lines, word);
        int oldStart = target.StartMs!.Value, oldEnd = target.EndMs!.Value;
        var (previousRef, nextRef) = LyricsTiming.GetSyncedNeighbours(lines, word);

        long lo = LowestStart(lines, previousRef);
        long hi = HighestEnd(lines, nextRef, durationMs, oldEnd) - (oldEnd - oldStart);
        var start = (int)Math.Clamp((long)oldStart + deltaMs, lo, Math.Max(lo, hi));

        target.StartMs = start;
        target.EndMs = start + (oldEnd - oldStart);
        FollowBoundary(lines, previousRef, word, oldStart, start);
        return start - oldStart;
    }

    /// <summary>
    /// Desplaza todas las palabras sincronizadas de una frase a la vez, conservando sus duraciones y
    /// las pausas entre ellas. Se detiene en las palabras sincronizadas de las frases vecinas.
    /// Devuelve el desplazamiento aplicado (0 si la frase no tiene palabras sincronizadas).
    /// </summary>
    /// <param name="durationMs">Duración del audio; 0 si no se conoce.</param>
    public static int ShiftLine(IReadOnlyList<LyricLine> lines, int line, int deltaMs, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(line, lines.Count);

        var words = lines[line].Words;
        var first = words.FindIndex(word => word.StartMs is not null);
        if (first < 0)
            return 0;

        var last = words.FindLastIndex(word => word.StartMs is not null);
        RequireSynced(lines, new WordRef(line, first));
        RequireSynced(lines, new WordRef(line, last));

        var previousRef = LyricsTiming.GetSyncedNeighbours(lines, new WordRef(line, first)).Previous;
        var nextRef = LyricsTiming.GetSyncedNeighbours(lines, new WordRef(line, last)).Next;

        long lowestDelta = LowestStart(lines, previousRef) - words[first].StartMs!.Value;
        long highestDelta = HighestEnd(lines, nextRef, durationMs, words[last].EndMs!.Value) - words[last].EndMs!.Value;
        var delta = (int)Math.Clamp((long)deltaMs, Math.Min(lowestDelta, 0), Math.Max(highestDelta, 0));

        foreach (var word in words)
        {
            if (word.StartMs is not { } start)
                continue;

            word.StartMs = start + delta;
            word.EndMs += delta;
        }

        // La palabra anterior es de otra frase: su fin solo se recorta si la frase la alcanza.
        if (previousRef is { } p && At(lines, p) is { } previous && previous.EndMs > words[first].StartMs)
            previous.EndMs = words[first].StartMs;

        return delta;
    }

    // El borde compartido con la palabra anterior de la misma frase la acompaña; en cualquier otro
    // caso su fin solo se recorta para que no pise a la que se ha movido.
    private static void FollowBoundary(IReadOnlyList<LyricLine> lines, WordRef? previousRef, WordRef word, int oldStart, int newStart)
    {
        if (previousRef is not { } p)
            return;

        var previous = At(lines, p);
        var shared = p.Line == word.Line && p.Word == word.Word - 1 && previous.EndMs == oldStart;
        if (shared || previous.EndMs > newStart)
            previous.EndMs = newStart;
    }

    private static long LowestStart(IReadOnlyList<LyricLine> lines, WordRef? previousRef) =>
        previousRef is { } p ? (long)At(lines, p).StartMs!.Value + TimingRules.MinWordMs : 0;

    // Sin palabra siguiente el tope es el final del audio; si no se conoce, o la palabra ya lo
    // sobrepasa (audio cambiado por otro más corto), no se le impone uno más bajo que el actual.
    private static long HighestEnd(IReadOnlyList<LyricLine> lines, WordRef? nextRef, int durationMs, int currentEnd) =>
        nextRef is { } n ? At(lines, n).StartMs!.Value
        : durationMs > 0 ? Math.Max(durationMs, currentEnd)
        : int.MaxValue;

    private static LyricWord At(IReadOnlyList<LyricLine> lines, WordRef word) => lines[word.Line].Words[word.Word];

    private static LyricWord RequireSynced(IReadOnlyList<LyricLine> lines, WordRef word)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (word.Line < 0 || word.Line >= lines.Count || word.Word < 0 || word.Word >= lines[word.Line].Words.Count)
            throw new ArgumentOutOfRangeException(nameof(word), word, "La palabra no existe en la letra.");

        var target = At(lines, word);
        if (target.StartMs is null || target.EndMs is null)
            throw new InvalidOperationException("Solo se pueden ajustar palabras ya sincronizadas.");

        return target;
    }
}
