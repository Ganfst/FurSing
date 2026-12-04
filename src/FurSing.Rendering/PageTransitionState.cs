namespace FurSing.Rendering;

/// <summary>Cómo se ve una página en un instante por efecto de su transición de entrada o de salida.</summary>
/// <param name="Opacity">Opacidad de todo lo de la página, de 0 a 1.</param>
/// <param name="OffsetRows">Desplazamiento vertical del bloque en filas; positivo es hacia abajo.</param>
/// <param name="Scale">Escala del bloque respecto a su centro.</param>
public readonly record struct PageTransitionState(double Opacity, double OffsetRows, double Scale)
{
    /// <summary>La página tal cual: opaca, en su sitio y a su tamaño.</summary>
    public static PageTransitionState Identity { get; } = new(1, 0, 1);

    /// <summary>Verdadero cuando dibujar la página no necesita capa ni transformación.</summary>
    public bool IsIdentity => Opacity >= 1 && OffsetRows == 0 && Scale == 1;
}
