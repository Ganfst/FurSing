using System.Runtime.CompilerServices;
using FurSing.Core.Model;

namespace FurSing.Core.Timing;

/// <summary>
/// Reglas de sincronización de la letra. Una letra está en forma normal cuando (N1) inicio y fin son ambos
/// nulos o ambos no nulos, (N2) toda palabra sincronizada cumple <c>StartMs &gt;= 0</c> y <c>EndMs &gt;= StartMs + 50</c>, y
/// (N3) entre dos palabras sincronizadas consecutivas <c>b.StartMs &gt;= a.StartMs + 50</c> y <c>a.EndMs &lt;= b.StartMs</c>.
/// </summary>
/// <remarks>
/// Orden de documento: frase por frase y palabra por palabra; las frases sin palabras se ignoran.
/// El cursor <c>k</c> es la primera palabra sin sincronizar, <c>p</c> la palabra inmediatamente anterior
/// (siempre sincronizada) y <c>c</c> la primera sincronizada posterior a <c>k</c>.
/// </remarks>
public static class LyricsTiming
{
    /// <summary>Convierte un tiempo a milisegundos enteros: redondea alejándose de cero y limita a [0, <see cref="int.MaxValue"/>].</summary>
    public static int ToMilliseconds(TimeSpan time)
    {
        var ms = Math.Round(time.TotalMilliseconds, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(ms, 0, int.MaxValue);
    }

    /// <summary>
    /// Compensa el retardo de una pulsación: <c>max(0, posición - cola - latencia)</c>. La cola solo cuenta
    /// entre 20 y 500 ms (fuera de ese rango se ignora) y la latencia se limita a 0..1000 ms.
    /// </summary>
    public static int CompensateMarkTime(int positionMs, int queueDelayMs, int latencyMs)
    {
        var queue = queueDelayMs is >= TimingRules.MinQueueDelayMs and <= TimingRules.MaxQueueDelayMs ? queueDelayMs : 0;
        var latency = Math.Clamp(latencyMs, 0, TimingRules.MaxLatencyMs);
        return (int)Math.Max(0L, (long)positionMs - queue - latency);
    }

    /// <summary>Cuenta las palabras totales y las sincronizadas.</summary>
    public static TimingStats Count(IReadOnlyList<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        int total = 0, synced = 0;
        foreach (var line in lines)
        {
            foreach (var word in line.Words)
            {
                total++;
                if (word.StartMs is not null)
                    synced++;
            }
        }

        return new TimingStats(total, synced);
    }

    /// <summary>Devuelve <c>k</c>, la primera palabra sin sincronizar, o <c>null</c> si todas lo están (o no hay palabras).</summary>
    public static WordRef? FindNextToMark(IReadOnlyList<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
            {
                if (lines[l].Words[w].StartMs is null)
                    return new WordRef(l, w);
            }
        }

        return null;
    }

    /// <summary>Devuelve las palabras sincronizadas más cercanas antes y después de <paramref name="word"/>, que puede estar o no sincronizada.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="word"/> no existe en la letra.</exception>
    public static (WordRef? Previous, WordRef? Next) GetSyncedNeighbours(IReadOnlyList<LyricLine> lines, WordRef word)
    {
        ArgumentNullException.ThrowIfNull(lines);
        Require(lines, word);

        WordRef? previous = null;
        for (var r = Before(lines, word); r is not null; r = Before(lines, r.Value))
        {
            if (At(lines, r.Value).StartMs is not null)
            {
                previous = r;
                break;
            }
        }

        WordRef? next = null;
        for (var r = After(lines, word); r is not null; r = After(lines, r.Value))
        {
            if (At(lines, r.Value).StartMs is not null)
            {
                next = r;
                break;
            }
        }

        return (previous, next);
    }

    /// <summary>
    /// Marca la siguiente palabra (<c>k</c>) en <paramref name="timeMs"/>. Límites: inferior = inicio de <c>p</c> + 50 (con guarda
    /// de reanudación, + 150 si cabe); superior = inicio de <c>c</c> - 50 y duración - 50. Un rechazo no cambia nada;
    /// una aceptación cambia solo a <c>k</c> y, posiblemente, el fin de <c>p</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeMs"/> es negativo.</exception>
    public static MarkResult Mark(IReadOnlyList<LyricLine> lines, int timeMs, TimingOptions options, bool resumeGuard = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegative(timeMs);

        if (FindNextToMark(lines) is not { } k)
            return new MarkResult(MarkOutcome.NothingToMark, null, null);

        var p = Before(lines, k);                       // siempre sincronizada: k es la primera sin marcar
        var c = GetSyncedNeighbours(lines, k).Next;
        long lo = p is null ? 0 : (long)At(lines, p.Value).StartMs!.Value + TimingRules.MinWordMs;
        long? hiNext = c is null ? null : (long)At(lines, c.Value).StartMs!.Value - TimingRules.MinWordMs;
        long? hiEnd = options.DurationMs > 0 ? (long)options.DurationMs - TimingRules.MinWordMs : null;

        if (hiNext is { } room && room < lo)
            return new MarkResult(MarkOutcome.NoRoom, k, null);

        if (resumeGuard && p is not null)
        {
            var guarded = (long)At(lines, p.Value).StartMs!.Value + TimingRules.ResumeGuardMs;
            if ((hiNext is null || guarded <= hiNext) && (hiEnd is null || guarded <= hiEnd))
                lo = guarded;
        }

        if (timeMs < lo)
            return new MarkResult(MarkOutcome.TooCloseToPrevious, k, null);
        if (hiNext is { } limitNext && timeMs > limitNext)
            return new MarkResult(MarkOutcome.TooCloseToNext, k, null);
        if (hiEnd is { } limitEnd && timeMs > limitEnd)
            return new MarkResult(MarkOutcome.PastAudioEnd, k, null);

        var word = At(lines, k);
        word.StartMs = timeMs;
        word.EndMs = DeriveEndCore(lines, k, options.PhraseEndCapMs, options.DurationMs);

        if (p is { } previous)
        {
            var before = At(lines, previous);

            // En la misma frase el fin de la anterior es el inicio de la nueva; en otra frase solo se recorta
            // (el fin de una palabra final de frase nunca se alarga por una marca posterior).
            before.EndMs = previous.Line == k.Line ? timeMs : Math.Min(before.EndMs ?? timeMs, timeMs);
        }

        return new MarkResult(MarkOutcome.Accepted, k, p);
    }

    /// <summary>
    /// Calcula el fin de una palabra sincronizada sin modificar nada: el inicio de la siguiente palabra si es de la misma
    /// frase y está sincronizada; si no, inicio + tope, limitado por la siguiente palabra sincronizada y por la duración.
    /// Devuelve <c>null</c> si la palabra no está sincronizada.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="word"/> no existe en la letra.</exception>
    public static int? DeriveEnd(IReadOnlyList<LyricLine> lines, WordRef word, TimingOptions options)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);
        Require(lines, word);

        return At(lines, word).StartMs is null ? null : DeriveEndCore(lines, word, options.PhraseEndCapMs, options.DurationMs);
    }

    /// <summary>Borra los tiempos de todas las palabras y devuelve cuántas estaban sincronizadas.</summary>
    public static int ClearAll(IReadOnlyList<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var cleared = 0;
        foreach (var line in lines)
        {
            foreach (var word in line.Words)
            {
                if (word.StartMs is not null)
                    cleared++;
                word.StartMs = null;
                word.EndMs = null;
            }
        }

        return cleared;
    }

    /// <summary>
    /// Borra los tiempos de <paramref name="first"/> y de todas las palabras posteriores; devuelve cuántas estaban sincronizadas.
    /// Si se borró alguna y hay una palabra sincronizada antes, la última de ellas recupera su fin derivado.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="first"/> no existe en la letra.</exception>
    public static int ClearFrom(IReadOnlyList<LyricLine> lines, WordRef first, TimingOptions options)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);
        Require(lines, first);

        var cleared = 0;
        for (WordRef? r = first; r is not null; r = After(lines, r.Value))
        {
            var word = At(lines, r.Value);
            if (word.StartMs is not null)
                cleared++;
            word.StartMs = null;
            word.EndMs = null;
        }

        if (cleared > 0)
            RestoreEndOfPreviousSynced(lines, first, options);

        return cleared;
    }

    /// <summary>
    /// Borra los tiempos de una palabra. Si no estaba sincronizada devuelve <c>false</c> sin cambiar nada; si lo estaba,
    /// la última palabra sincronizada anterior recupera su fin derivado y devuelve <c>true</c>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="word"/> no existe en la letra.</exception>
    public static bool ClearWord(IReadOnlyList<LyricLine> lines, WordRef word, TimingOptions options)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);
        Require(lines, word);

        var target = At(lines, word);
        if (target.StartMs is null)
            return false;

        target.StartMs = null;
        target.EndMs = null;
        RestoreEndOfPreviousSynced(lines, word, options);
        return true;
    }

    /// <summary>Devuelve la primera palabra, en orden de documento, con <c>StartMs &lt;= posición &lt; EndMs</c>; <c>null</c> si no hay.</summary>
    public static WordRef? FindWordAt(IReadOnlyList<LyricLine> lines, int positionMs)
    {
        ArgumentNullException.ThrowIfNull(lines);

        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
            {
                var word = lines[l].Words[w];
                if (word.StartMs is { } start && word.EndMs is { } end && start <= positionMs && positionMs < end)
                    return new WordRef(l, w);
            }
        }

        return null;
    }

    /// <summary>Devuelve la primera palabra sincronizada, en orden de documento, cuyo fin es posterior a la posición; <c>null</c> si no hay.</summary>
    public static WordRef? FindFirstEndingAfter(IReadOnlyList<LyricLine> lines, int positionMs)
    {
        ArgumentNullException.ThrowIfNull(lines);

        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
            {
                var word = lines[l].Words[w];
                if (word.StartMs is not null && word.EndMs is { } end && end > positionMs)
                    return new WordRef(l, w);
            }
        }

        return null;
    }

    /// <summary>
    /// Decide desde dónde reproducir para sincronizar la palabra <c>k</c>. Usa la posición si el usuario la eligió y queda al menos
    /// 500 ms de margen; si no, 2 s antes de <c>p</c>; sin <c>p</c> ni <c>c</c> usa la posición; en otro caso 0.
    /// </summary>
    public static SyncStartPlan PlanStart(IReadOnlyList<LyricLine> lines, int positionMs, bool positionIsUserChoice, TimingOptions options)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);

        if (FindNextToMark(lines) is not { } k)
            return new SyncStartPlan(SyncStartOutcome.NothingToMark, null, 0);

        var p = Before(lines, k);
        var c = GetSyncedNeighbours(lines, k).Next;
        long lo = p is null ? 0 : (long)At(lines, p.Value).StartMs!.Value + TimingRules.MinWordMs;
        long hi = long.MaxValue;

        if (c is not null)
        {
            hi = (long)At(lines, c.Value).StartMs!.Value - TimingRules.MinWordMs;
            if (hi < lo)
                return new SyncStartPlan(SyncStartOutcome.NoRoom, k, 0);
        }

        if (options.DurationMs > 0)
        {
            var end = (long)options.DurationMs - TimingRules.MinWordMs;
            if (end < lo)
                return new SyncStartPlan(SyncStartOutcome.PastAudioEnd, k, 0);
            hi = Math.Min(hi, end);
        }

        var position = Math.Max(0, positionMs);
        var usable = (long)position + TimingRules.MinLeadInMs <= hi;

        int start;
        if (positionIsUserChoice && usable)
            start = position;
        else if (p is not null)
            start = Math.Max(0, At(lines, p.Value).StartMs!.Value - TimingRules.PreRollMs);
        else if (c is null && usable)
            start = position;   // letra sin sincronizar: se empieza desde la posición actual
        else
            start = 0;

        return new SyncStartPlan(SyncStartOutcome.Ready, k, start);
    }

    /// <summary>Es <c>true</c> exactamente cuando hay <c>k</c>, hay <c>c</c> y <c>timeMs &gt; c.StartMs - 50</c>: ya no se puede marcar <c>k</c>.</summary>
    public static bool HasPassedMarkWindow(IReadOnlyList<LyricLine> lines, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (FindNextToMark(lines) is not { } k || GetSyncedNeighbours(lines, k).Next is not { } c)
            return false;

        return timeMs > (long)At(lines, c).StartMs!.Value - TimingRules.MinWordMs;
    }

    /// <summary>
    /// Repara la letra hasta la forma normal sin mirar la duración del audio: quita fines de palabras sin inicio, desincroniza
    /// las palabras con inicio negativo o a menos de 50 ms de la anterior, recorta los fines que pisan a la siguiente y
    /// deriva los fines que faltan o son menores de 50 ms. Devuelve cuántas palabras distintas cambiaron; es idempotente.
    /// </summary>
    public static int Normalize(IReadOnlyList<LyricLine> lines, int phraseEndCapMs = TimingRules.DefaultPhraseEndCapMs)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var cap = Math.Clamp(phraseEndCapMs, TimingRules.MinPhraseEndCapMs, TimingRules.MaxPhraseEndCapMs);
        var changed = new HashSet<LyricWord>(ReferenceEqualityComparer.Instance);
        var needsEnd = new List<WordRef>();
        LyricWord? last = null;

        for (var l = 0; l < lines.Count; l++)
        {
            for (var w = 0; w < lines[l].Words.Count; w++)
            {
                var word = lines[l].Words[w];
                if (word.StartMs is not { } start)
                {
                    if (word.EndMs is not null)
                    {
                        word.EndMs = null;
                        changed.Add(word);
                    }

                    continue;
                }

                if (start < 0 || (last is not null && start < (long)last.StartMs!.Value + TimingRules.MinWordMs))
                {
                    word.StartMs = null;
                    word.EndMs = null;
                    changed.Add(word);
                    continue;
                }

                if (last is { EndMs: { } lastEnd } && lastEnd > start)
                {
                    last.EndMs = start;
                    changed.Add(last);
                }

                if (word.EndMs is not { } end || end < (long)start + TimingRules.MinWordMs)
                    needsEnd.Add(new WordRef(l, w));

                last = word;
            }
        }

        foreach (var r in needsEnd)
        {
            var word = At(lines, r);
            word.EndMs = DeriveEndCore(lines, r, cap, durationMs: 0);
            changed.Add(word);
        }

        return changed.Count;
    }

    // Tras desincronizar desde "from", la última palabra sincronizada anterior deja de tener sucesora y recupera su fin derivado.
    private static void RestoreEndOfPreviousSynced(IReadOnlyList<LyricLine> lines, WordRef from, TimingOptions options)
    {
        if (GetSyncedNeighbours(lines, from).Previous is { } previous)
            At(lines, previous).EndMs = DeriveEndCore(lines, previous, options.PhraseEndCapMs, options.DurationMs);
    }

    private static int DeriveEndCore(IReadOnlyList<LyricLine> lines, WordRef word, int capMs, int durationMs)
    {
        var start = At(lines, word).StartMs!.Value;

        if (After(lines, word) is { } n && n.Line == word.Line && At(lines, n).StartMs is { } nextStart)
            return nextStart;

        var end = (long)start + capMs;
        if (GetSyncedNeighbours(lines, word).Next is { } c)
            end = Math.Min(end, At(lines, c).StartMs!.Value);
        if (durationMs > 0 && durationMs >= (long)start + TimingRules.MinWordMs)
            end = Math.Min(end, durationMs);

        return (int)Math.Min(end, int.MaxValue);
    }

    private static LyricWord At(IReadOnlyList<LyricLine> lines, WordRef r) => lines[r.Line].Words[r.Word];

    private static WordRef? Before(IReadOnlyList<LyricLine> lines, WordRef r)
    {
        if (r.Word > 0)
            return new WordRef(r.Line, r.Word - 1);

        for (var l = r.Line - 1; l >= 0; l--)
        {
            if (lines[l].Words.Count > 0)
                return new WordRef(l, lines[l].Words.Count - 1);
        }

        return null;
    }

    private static WordRef? After(IReadOnlyList<LyricLine> lines, WordRef r)
    {
        if (r.Word + 1 < lines[r.Line].Words.Count)
            return new WordRef(r.Line, r.Word + 1);

        for (var l = r.Line + 1; l < lines.Count; l++)
        {
            if (lines[l].Words.Count > 0)
                return new WordRef(l, 0);
        }

        return null;
    }

    private static void Require(IReadOnlyList<LyricLine> lines, WordRef r, [CallerArgumentExpression(nameof(r))] string? parameterName = null)
    {
        if (r.Line < 0 || r.Line >= lines.Count || r.Word < 0 || r.Word >= lines[r.Line].Words.Count)
            throw new ArgumentOutOfRangeException(parameterName, r, "La palabra no existe en la letra.");
    }
}
