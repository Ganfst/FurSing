using CommunityToolkit.Mvvm.ComponentModel;

namespace FurSing.App.ViewModels;

/// <summary>Un paso de la guía tal como lo muestran la barra, la bienvenida y la guía superpuesta.</summary>
public sealed partial class GuideStepItem(GuideStep step, int number, string title, string longTitle, string description)
    : ObservableObject
{
    public GuideStep Step { get; } = step;

    /// <summary>De 1 a 5.</summary>
    public int Number { get; } = number;

    /// <summary>La palabra corta de la barra.</summary>
    public string Title { get; } = title;

    public string LongTitle { get; } = longTitle;

    public string Description { get; } = description;

    [ObservableProperty]
    private GuideStepState _state = GuideStepState.Pending;
}
