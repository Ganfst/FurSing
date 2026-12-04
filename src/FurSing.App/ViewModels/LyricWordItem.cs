using CommunityToolkit.Mvvm.ComponentModel;

namespace FurSing.App.ViewModels;

/// <summary>Una palabra de la letra tal como se muestra en la ventana principal.</summary>
public sealed partial class LyricWordItem(string text) : ObservableObject
{
    public string Text { get; } = text;

    [ObservableProperty]
    private LyricWordState _state;
}
