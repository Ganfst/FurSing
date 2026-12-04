namespace FurSing.Rendering;

/// <summary>Qué hay que dibujar de una palabra en un instante según su efecto.</summary>
/// <param name="Fill">Fracción de la palabra, de izquierda a derecha, que lleva el color de resaltado.</param>
/// <param name="FillOpacity">Opacidad con la que se mezcla el resaltado sobre la palabra.</param>
/// <param name="Scale">Escala del dibujo de la palabra respecto a su propio centro.</param>
/// <param name="Bar">Fracción del ancho de la palabra que cubre la barra subrayada; 0 si no hay barra.</param>
public readonly record struct WordEffectState(double Fill, double FillOpacity, double Scale, double Bar)
{
    /// <summary>La palabra aún no se canta: color de texto y sin adornos.</summary>
    public static WordEffectState Idle { get; } = new(0, 1, 1, 0);
}
