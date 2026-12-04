namespace FurSing.Core.Timing;

/// <summary>Posición de una palabra en la letra: índice de la frase e índice de la palabra dentro de ella.</summary>
/// <param name="Line">Índice de la frase.</param>
/// <param name="Word">Índice de la palabra dentro de la frase.</param>
public readonly record struct WordRef(int Line, int Word) : IComparable<WordRef>
{
    /// <summary>Compara en orden de documento: primero por frase y después por palabra.</summary>
    public int CompareTo(WordRef other) => Line != other.Line ? Line.CompareTo(other.Line) : Word.CompareTo(other.Word);

    /// <inheritdoc />
    public override string ToString() => $"({Line},{Word})";
}
