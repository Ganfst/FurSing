using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FurSing.App.Preview;
using FurSing.App.Timeline;
using FurSing.Core.Settings;
using Microsoft.Win32;

namespace FurSing.App.Services;

/// <summary>
/// La apariencia real: el icono de cada ventana abierta y de las que se abran después, y el tema de la aplicación.
/// </summary>
public sealed class WindowAppearance : IAppearance
{
    private static WindowAppearance? _current;

    private ImageSource? _icon;
    private string _theme = AppThemes.System;
    private bool _followingSystem;

    public WindowAppearance()
    {
        // El manejador de clase no se puede quitar: se registra una sola vez por proceso y mira siempre la última instancia.
        if (_current is null)
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnWindowLoaded));

        _current = this;
    }

    public void ApplyIcon(string iconId)
    {
        _icon = DecodeIcon(AppIconRenderer.CreateIco(AppIconIds.Normalize(iconId)));

        if (Application.Current is not { } application)
            return;

        foreach (Window window in application.Windows)
            window.Icon = _icon;
    }

    public void ApplyTheme(string theme)
    {
        _theme = AppThemes.Normalize(theme);

        if (!_followingSystem)
        {
            // Con «system», Windows avisa cuando el usuario cambia de tema: se vuelve a resolver sin reiniciar.
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            _followingSystem = true;
        }

        ApplyThemeResources();
    }

    private void ApplyThemeResources()
    {
        if (Application.Current is not { } application)
            return;

        BrandTheme.Apply(application, _theme);

        // El lienzo de la línea de tiempo lee sus colores al pintar: no se entera solo de que los recursos cambiaron.
        foreach (Window window in application.Windows)
            RefreshCanvases(window);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color) || _theme != AppThemes.System)
            return;

        // El aviso llega desde el hilo de mensajes de SystemEvents, no desde el de la interfaz.
        Application.Current?.Dispatcher.BeginInvoke(ApplyThemeResources);
    }

    private static void RefreshCanvases(DependencyObject node)
    {
        switch (node)
        {
            case TimelineControl timeline:
                timeline.RefreshTheme();
                break;
            case KaraokePreview preview:
                preview.RefreshTheme();
                break;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            RefreshCanvases(VisualTreeHelper.GetChild(node, i));
    }

    private static void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Window window && ReferenceEquals(e.OriginalSource, window) && _current?._icon is { } icon)
            window.Icon = icon;
    }

    private static ImageSource DecodeIcon(byte[] ico)
    {
        // El marco conserva su decodificador: WPF elige de él el tamaño para la barra de título y para la de tareas.
        using var stream = new MemoryStream(ico);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
