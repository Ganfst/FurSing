namespace FurSing.App.ViewModels;

/// <summary>Un valor de una lista de opciones con su nombre para mostrar.</summary>
public sealed record ChoiceOption<T>(T Value, string Label);
