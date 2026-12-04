using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.App.Services;

namespace FurSing.App.ViewModels;

/// <summary>Una variante del icono en la ventana de Ajustes. Marcarla como elegida la elige en los ajustes.</summary>
public sealed class AppIconOption : ObservableObject
{
    private const int PreviewPixels = 64;

    private readonly SettingsViewModel _owner;
    private bool _isSelected;

    internal AppIconOption(SettingsViewModel owner, string id, string name, bool isSelected)
    {
        _owner = owner;
        Id = id;
        Name = name;
        _isSelected = isSelected;
        Preview = CreatePreview(id);
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>Imagen pequeña (64 px) ya congelada, lista para mostrar.</summary>
    public ImageSource Preview { get; }

    /// <summary>Se puede marcar desde la ventana (botón de opción); desmarcar solo ocurre al elegir otra variante.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (value)
                _owner.SelectedIcon = this;
            else
                OnPropertyChanged();
        }
    }

    internal void SetSelected(bool value) => SetProperty(ref _isSelected, value, nameof(IsSelected));

    private static ImageSource CreatePreview(string id)
    {
        using var stream = new MemoryStream(AppIconRenderer.CreatePng(id, PreviewPixels));
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
