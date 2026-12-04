namespace FurSing.Rendering;

/// <summary>Un trozo de una palabra que se dibuja con una sola tipografía.</summary>
/// <param name="Text">Texto a dibujar, ya depurado de los caracteres que no se pueden componer.</param>
/// <param name="Face">0 es la tipografía principal; k &gt; 0 es la k-ésima tipografía de reserva del conjunto.</param>
/// <param name="IsColor">La tipografía tiene glifos de color (emojis): se dibujan con sus colores, sin contorno ni resaltado.</param>
public readonly record struct TextRun(string Text, int Face, bool IsColor);
