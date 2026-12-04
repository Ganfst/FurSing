using FurSing.Core.Model;

namespace FurSing.Core.Timing;

/// <summary>
/// Copia de los tiempos de una letra. Sirve para aplicar un arrastre siempre sobre el estado en que
/// empezó, y para deshacerlo si se cancela.
/// </summary>
public sealed class TimingSnapshot
{
    private readonly (int? Start, int? End)[][] _times;

    private TimingSnapshot((int? Start, int? End)[][] times) => _times = times;

    /// <summary>Copia los tiempos actuales de todas las palabras.</summary>
    public static TimingSnapshot Capture(IReadOnlyList<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var times = new (int? Start, int? End)[lines.Count][];
        for (var l = 0; l < lines.Count; l++)
        {
            var words = lines[l].Words;
            times[l] = new (int? Start, int? End)[words.Count];
            for (var w = 0; w < words.Count; w++)
                times[l][w] = (words[w].StartMs, words[w].EndMs);
        }

        return new TimingSnapshot(times);
    }

    /// <summary>
    /// Devuelve la letra a los tiempos copiados. Si la letra ya no tiene las mismas frases y palabras,
    /// no cambia nada y devuelve <c>false</c>.
    /// </summary>
    public bool Restore(IReadOnlyList<LyricLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count != _times.Length)
            return false;

        for (var l = 0; l < lines.Count; l++)
        {
            if (lines[l].Words.Count != _times[l].Length)
                return false;
        }

        for (var l = 0; l < lines.Count; l++)
        {
            var words = lines[l].Words;
            for (var w = 0; w < words.Count; w++)
            {
                words[w].StartMs = _times[l][w].Start;
                words[w].EndMs = _times[l][w].End;
            }
        }

        return true;
    }
}
