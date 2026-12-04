using FurSing.Core.Timing;

namespace FurSing.Rendering;

/// <summary>Una palabra con su posición horizontal ya calculada.</summary>
/// <param name="Word">Posición de la palabra en la letra.</param>
/// <param name="Text">Texto de la palabra, con su puntuación.</param>
/// <param name="X">Borde izquierdo, en píxeles del cuadro.</param>
/// <param name="Width">Ancho de la palabra con el tamaño de fuente de la página.</param>
public readonly record struct PlacedWord(WordRef Word, string Text, float X, float Width);
