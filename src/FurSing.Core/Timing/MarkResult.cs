namespace FurSing.Core.Timing;

/// <summary>Resultado de <see cref="LyricsTiming.Mark"/>.</summary>
/// <param name="Outcome">Qué ocurrió con la marca.</param>
/// <param name="Word">La palabra que se intentó marcar; <c>null</c> si no había ninguna.</param>
/// <param name="Previous">La palabra anterior, solo cuando la marca se aceptó y existía.</param>
public readonly record struct MarkResult(MarkOutcome Outcome, WordRef? Word, WordRef? Previous)
{
    /// <summary><c>true</c> cuando <see cref="Outcome"/> es <see cref="MarkOutcome.Accepted"/>.</summary>
    public bool IsAccepted => Outcome == MarkOutcome.Accepted;
}
