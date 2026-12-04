using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FurSing.App.Converters;

/// <summary>Visible cuando el texto no está vacío; así una línea que solo importa en un estado no deja hueco en los demás.</summary>
public sealed class NonEmptyTextToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
