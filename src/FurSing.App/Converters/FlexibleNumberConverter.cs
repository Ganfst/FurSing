using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FurSing.App.Converters;

/// <summary>
/// Número decimal que se escribe con coma o con punto, sea cual sea el idioma de Windows.
/// Un texto que no es un número devuelve <see cref="DependencyProperty.UnsetValue"/>.
/// Sirve también a los deslizadores, que entregan y esperan números y no texto.
/// </summary>
public sealed class FlexibleNumberConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        targetType == typeof(double) && value is double or int
            ? System.Convert.ToDouble(value, CultureInfo.InvariantCulture)
            : value switch
            {
                double number => number.ToString("0.##", culture),
                int whole => whole.ToString(culture),
                _ => "",
            };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double number;
        switch (value)
        {
            case double fromSlider:
                number = fromSlider;
                break;
            case int whole:
                number = whole;
                break;
            default:
                var text = (value as string)?.Trim().Replace(',', '.') ?? "";
                if (!double.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out number))
                    return DependencyProperty.UnsetValue;
                break;
        }

        if (!double.IsFinite(number))
            return DependencyProperty.UnsetValue;
        // Un entero (los milisegundos de una transición) recibe el número redondeado.
        return targetType == typeof(int) ? (object)(int)Math.Round(Math.Clamp(number, int.MinValue, int.MaxValue)) : number;
    }
}
