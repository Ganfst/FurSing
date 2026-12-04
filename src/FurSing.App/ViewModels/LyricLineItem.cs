namespace FurSing.App.ViewModels;

/// <summary>Una frase de la letra tal como se muestra en la ventana principal.</summary>
/// <param name="Words">Las palabras de la frase, en orden.</param>
/// <param name="HasGapBefore">La frase abre una estrofa que no es la primera: se separa de la anterior.</param>
public sealed record LyricLineItem(IReadOnlyList<LyricWordItem> Words, bool HasGapBefore);
