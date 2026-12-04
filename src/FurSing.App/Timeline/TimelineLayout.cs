namespace FurSing.App.Timeline;

/// <summary>
/// Reparto vertical de la línea de tiempo, de arriba abajo: regla con los tiempos, forma de onda,
/// franja de frases y carril de palabras. La forma de onda se queda con la altura que sobra.
/// </summary>
public readonly record struct TimelineLayout(double Height)
{
    public const double RulerHeight = 20;
    public const double LineHeight = 12;
    public const double WordHeight = 30;

    private const double Gap = 5;
    private const double MinWaveformHeight = 20;

    public double WaveformTop => RulerHeight + 2;

    public double WaveformHeight => Math.Max(MinWaveformHeight, Height - WaveformTop - Gap - LineHeight - Gap - WordHeight - 2);

    public double LineTop => WaveformTop + WaveformHeight + Gap;

    public double WordTop => LineTop + LineHeight + Gap;

    public bool IsInLineStrip(double y) => y >= LineTop - 2 && y < LineTop + LineHeight + 2;

    public bool IsInWordLane(double y) => y >= WordTop - 2 && y <= WordTop + WordHeight + 2;
}
