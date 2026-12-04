using System.Windows;

namespace FurSing.App.Controls;

/// <summary>
/// Marca un elemento como una acción principal: lo viste con el estilo de acento. Al dejar de serlo vuelve
/// al estilo secundario, de modo que ningún botón lleva el acento fijo.
/// </summary>
public static class Emphasis
{
    public static readonly DependencyProperty IsPrimaryProperty = DependencyProperty.RegisterAttached(
        "IsPrimary", typeof(bool), typeof(Emphasis), new PropertyMetadata(false, OnIsPrimaryChanged));

    public static bool GetIsPrimary(DependencyObject element) => (bool)element.GetValue(IsPrimaryProperty);

    public static void SetIsPrimary(DependencyObject element, bool value) => element.SetValue(IsPrimaryProperty, value);

    private static void OnIsPrimaryChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement target)
            return;

        // Como referencia dinámica, para que el estilo siga al tema de la marca.
        target.SetResourceReference(FrameworkElement.StyleProperty, (bool)e.NewValue ? "PrimaryButton" : "SecondaryButton");
    }
}
