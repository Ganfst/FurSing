using CommunityToolkit.Mvvm.ComponentModel;

namespace FurSing.App.ViewModels;

/// <summary>Un módulo tal como lo muestra el carril: siempre la misma instancia, solo cambia su estado.</summary>
public sealed partial class ModuleNavItem(AppModule module, string title, string glyph) : ObservableObject
{
    public AppModule Module { get; } = module;

    public string Title { get; } = title;

    /// <summary>El carácter de la fuente de iconos.</summary>
    public string Glyph { get; } = glyph;

    /// <summary>El paso (o los pasos) de la guía de este módulo están hechos.</summary>
    [ObservableProperty]
    private bool _isDone;

    /// <summary>La guía está en un paso de este módulo.</summary>
    [ObservableProperty]
    private bool _isCurrent;

    /// <summary>Es el módulo a la vista.</summary>
    [ObservableProperty]
    private bool _isSelected;
}
