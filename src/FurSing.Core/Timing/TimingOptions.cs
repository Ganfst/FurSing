namespace FurSing.Core.Timing;

/// <summary>Parámetros que influyen en el cálculo de los fines de palabra.</summary>
public sealed record TimingOptions
{
    /// <param name="durationMs">Duración del audio; 0 o negativo significa "duración desconocida".</param>
    /// <param name="phraseEndCapMs">Tope del fin de la última palabra de una frase; se limita al rango válido.</param>
    public TimingOptions(int durationMs, int phraseEndCapMs = TimingRules.DefaultPhraseEndCapMs)
    {
        DurationMs = Math.Max(0, durationMs);
        PhraseEndCapMs = Math.Clamp(phraseEndCapMs, TimingRules.MinPhraseEndCapMs, TimingRules.MaxPhraseEndCapMs);
    }

    /// <summary>Duración del audio en milisegundos; 0 significa "duración desconocida".</summary>
    public int DurationMs { get; }

    /// <summary>Tope del fin de la última palabra de una frase, entre <see cref="TimingRules.MinPhraseEndCapMs"/> y <see cref="TimingRules.MaxPhraseEndCapMs"/>.</summary>
    public int PhraseEndCapMs { get; }
}
