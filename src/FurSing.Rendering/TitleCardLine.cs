namespace FurSing.Rendering;

/// <summary>Una línea de la tarjeta de título ya colocada.</summary>
/// <param name="Text">Texto tal como se dibuja (con la capitalización del estilo).</param>
/// <param name="FontSize">Tamaño de fuente final, en píxeles del cuadro.</param>
/// <param name="X">Borde izquierdo.</param>
/// <param name="RowTop">Borde superior de la fila.</param>
/// <param name="RowHeight">Alto de la fila.</param>
public readonly record struct TitleCardLine(string Text, float FontSize, float X, float RowTop, float RowHeight);
