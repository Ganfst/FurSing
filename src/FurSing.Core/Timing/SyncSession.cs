using FurSing.Core.Model;

namespace FurSing.Core.Timing;

/// <summary>
/// Máquina de estados de una pasada de sincronización. Modifica las frases que recibe. No guarda cursor:
/// la siguiente palabra es siempre la primera sin sincronizar.
/// </summary>
public sealed class SyncSession
{
    private readonly IReadOnlyList<LyricLine> _lines;
    private readonly TimingOptions _options;
    private readonly int _latencyMs;
    private bool _guardArmed;

    /// <param name="lines">Letra que se sincroniza; la sesión la modifica.</param>
    /// <param name="options">Duración del audio y tope de fin de frase.</param>
    /// <param name="latencyMs">Compensación de latencia; se limita a 0..<see cref="TimingRules.MaxLatencyMs"/>.</param>
    public SyncSession(IReadOnlyList<LyricLine> lines, TimingOptions options, int latencyMs)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);

        _lines = lines;
        _options = options;
        _latencyMs = Math.Clamp(latencyMs, 0, TimingRules.MaxLatencyMs);
    }

    /// <summary>Indica si hay una pasada en curso. Una sesión nueva no está en marcha.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>La siguiente palabra a marcar, esté o no en marcha la sesión.</summary>
    public WordRef? NextWord => LyricsTiming.FindNextToMark(_lines);

    /// <summary>
    /// Planifica e inicia la pasada. Con <see cref="SyncStartOutcome.Ready"/> la sesión queda en marcha y la guarda de
    /// reanudación armada; con cualquier otro resultado sigue detenida. El llamador salta a <c>StartMs</c> y reproduce.
    /// </summary>
    /// <exception cref="InvalidOperationException">La sesión ya está en marcha.</exception>
    public SyncStartPlan Begin(int positionMs, bool positionIsUserChoice)
    {
        if (IsRunning)
            throw new InvalidOperationException("La sesión de sincronización ya está en marcha.");

        var plan = LyricsTiming.PlanStart(_lines, positionMs, positionIsUserChoice, _options);
        if (plan.Outcome == SyncStartOutcome.Ready)
        {
            IsRunning = true;
            _guardArmed = true;
        }

        return plan;
    }

    /// <summary>
    /// Registra una pulsación: compensa cola y latencia y marca la siguiente palabra (con la guarda si está armada).
    /// Al aceptarse se desarma la guarda y, si ya no quedan palabras sin sincronizar, la sesión se detiene.
    /// Un rechazo no cambia la guarda.
    /// </summary>
    /// <exception cref="InvalidOperationException">La sesión no está en marcha.</exception>
    public MarkResult Tap(int rawPositionMs, int queueDelayMs = 0)
    {
        RequireRunning();

        var time = LyricsTiming.CompensateMarkTime(rawPositionMs, queueDelayMs, _latencyMs);
        var result = LyricsTiming.Mark(_lines, time, _options, resumeGuard: _guardArmed);
        if (result.IsAccepted)
        {
            _guardArmed = false;
            if (LyricsTiming.FindNextToMark(_lines) is null)
                IsRunning = false;
        }

        return result;
    }

    /// <summary>Indica si, con la latencia descontada, la posición ya pasó la ventana para marcar la siguiente palabra. Falso si no está en marcha.</summary>
    public bool HasPassedWindow(int rawPositionMs)
        => IsRunning && LyricsTiming.HasPassedMarkWindow(_lines, (int)Math.Max(0L, (long)rawPositionMs - _latencyMs));

    /// <summary>
    /// Deshace la marca de la palabra inmediatamente anterior a la siguiente (de esta o de sesiones anteriores), una por llamada,
    /// y vuelve a armar la guarda. Devuelve <c>null</c> sin cambiar nada si no hay palabra anterior.
    /// </summary>
    /// <exception cref="InvalidOperationException">La sesión no está en marcha.</exception>
    public SyncUndo? Undo()
    {
        RequireRunning();

        if (NextWord is not { } next || LyricsTiming.GetSyncedNeighbours(_lines, next).Previous is not { } undone)
            return null;

        var start = _lines[undone.Line].Words[undone.Word].StartMs!.Value;
        LyricsTiming.ClearWord(_lines, undone, _options);
        _guardArmed = true;
        return new SyncUndo(undone, Math.Max(0, start - TimingRules.PreRollMs));
    }

    /// <summary>Detiene la sesión. Se puede llamar varias veces.</summary>
    public void Stop() => IsRunning = false;

    private void RequireRunning()
    {
        if (!IsRunning)
            throw new InvalidOperationException("La sesión de sincronización no está en marcha.");
    }
}
