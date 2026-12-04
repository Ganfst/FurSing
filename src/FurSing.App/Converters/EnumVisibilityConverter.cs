using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FurSing.App.Converters;

/// <summary>Muestra un elemento solo mientras una propiedad de enumeración vale el nombre que lleva el parámetro.</summary>
public sealed class EnumVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name && string.Equals(value.ToString(), name, StringComparison.Ordinal)
            ? Visibility.Visible
            : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
