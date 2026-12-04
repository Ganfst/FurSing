using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.Timeline;

/// <summary>
/// Un arrastre en la línea de tiempo. Cada movimiento se aplica sobre los tiempos que había al
/// empezar, no sobre el movimiento anterior: así los topes con las palabras vecinas se calculan
/// siempre igual y cancelar deja la letra como estaba.
/// </summary>
public sealed class TimelineDrag
{
    private readonly IReadOnlyList<LyricLine> _lines;
    private readonly TimingSnapshot _snapshot;
    private readonly int _durationMs;
    private readonly int _originalStartMs;
    private readonly int _originalEndMs;
    private readonly bool _endStaysWithNext;

    /// <param name="hit">Lo que se arrastra: una palabra, uno de sus bordes o una frase.</param>
    /// <param name="durationMs">Duración del audio; 0 si no se conoce.</param>
    public TimelineDrag(IReadOnlyList<LyricLine> lines, TimelineHit hit, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (hit.Kind == TimelineHitKind.Seek)
            throw new ArgumentException("Solo se arrastran palabras y frases.", nameof(hit));

        _lines = lines;
        _durationMs = durationMs;
        _snapshot = TimingSnapshot.Capture(lines);
        Hit = hit;

        if (hit.IsWord)
        {
            var words = lines[hit.Word.Line].Words;
            var word = words[hit.Word.Word];
            _originalStartMs = word.StartMs ?? 0;
            _originalEndMs = word.EndMs ?? 0;

            // Una palabra pegada a la siguiente de su frase no se despega de ella al moverla: lo que
            // cambia es cuándo entra. Solo una palabra con el final libre se desplaza entera.
            _endStaysWithNext = hit.Kind == TimelineHitKind.WordBody
                                && hit.Word.Word + 1 < words.Count
                                && words[hit.Word.Word + 1].StartMs is { } nextStart
                                && nextStart == _originalEndMs;
        }
    }

    public TimelineHit Hit { get; }

    /// <summary>El último movimiento dejó algún tiempo distinto del que había al empezar.</summary>
    public bool HasChanged { get; private set; }

    /// <summary>Aplica un desplazamiento total, en milisegundos, medido desde donde empezó el arrastre.</summary>
    public void Update(int deltaMs)
    {
        _snapshot.Restore(_lines);

        HasChanged = Hit.Kind switch
        {
            TimelineHitKind.WordStart => TimingEdit.MoveStart(_lines, Hit.Word, Offset(_originalStartMs, deltaMs)) != _originalStartMs,
            TimelineHitKind.WordEnd => TimingEdit.MoveEnd(_lines, Hit.Word, Offset(_originalEndMs, deltaMs), _durationMs) != _originalEndMs,
            TimelineHitKind.WordBody when _endStaysWithNext =>
                TimingEdit.MoveStart(_lines, Hit.Word, Offset(_originalStartMs, deltaMs)) != _originalStartMs,
            TimelineHitKind.WordBody => TimingEdit.ShiftWord(_lines, Hit.Word, deltaMs, _durationMs) != 0,
            TimelineHitKind.Line => TimingEdit.ShiftLine(_lines, Hit.Line, deltaMs, _durationMs) != 0,
            _ => false,
        };
    }

    /// <summary>Deja los tiempos como estaban al empezar.</summary>
    public void Cancel()
    {
        _snapshot.Restore(_lines);
        HasChanged = false;
    }

    private static int Offset(int value, int deltaMs) => (int)Math.Clamp((long)value + deltaMs, int.MinValue, int.MaxValue);
}
