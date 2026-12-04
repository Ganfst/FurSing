using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FurSing.App.Converters;

/// <summary>Visible cuando el valor es <c>false</c>; el contrario de <see cref="BooleanToVisibilityConverter"/>.</summary>
public sealed class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
