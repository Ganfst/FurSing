using System.Windows;

namespace FurSing.App.Controls;

/// <summary>
/// Los datos de un elemento del riel de módulos que su estilo necesita: el glifo del icono y si el paso
/// está hecho o es el actual. Van como propiedades adjuntas porque la plantilla es común a todos los elementos.
/// </summary>
public static class Nav
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.RegisterAttached(
        "Glyph", typeof(string), typeof(Nav), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsDoneProperty = DependencyProperty.RegisterAttached(
        "IsDone", typeof(bool), typeof(Nav), new PropertyMetadata(false));

    public static readonly DependencyProperty IsCurrentProperty = DependencyProperty.RegisterAttached(
        "IsCurrent", typeof(bool), typeof(Nav), new PropertyMetadata(false));

    public static string GetGlyph(DependencyObject element) => (string)element.GetValue(GlyphProperty);

    public static void SetGlyph(DependencyObject element, string value) => element.SetValue(GlyphProperty, value);

    public static bool GetIsDone(DependencyObject element) => (bool)element.GetValue(IsDoneProperty);

    public static void SetIsDone(DependencyObject element, bool value) => element.SetValue(IsDoneProperty, value);

    public static bool GetIsCurrent(DependencyObject element) => (bool)element.GetValue(IsCurrentProperty);

    public static void SetIsCurrent(DependencyObject element, bool value) => element.SetValue(IsCurrentProperty, value);
}
