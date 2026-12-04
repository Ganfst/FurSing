namespace FurSing.Rendering;

/// <summary>Una frase colocada en su fila.</summary>
/// <param name="Line">Índice de la frase en la letra.</param>
/// <param name="BaselineOffset">Reservado: el dibujo calcula la línea base con las métricas de la fuente; el diseño lo deja en 0.</param>
/// <param name="RowTop">Borde superior de la fila.</param>
/// <param name="RowHeight">Alto de la fila.</param>
/// <param name="Words">Palabras de la frase, en orden.</param>
public sealed record PlacedLine(int Line, float BaselineOffset, float RowTop, float RowHeight, IReadOnlyList<PlacedWord> Words);
