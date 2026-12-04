using System.Globalization;
using System.Windows.Data;

namespace FurSing.App.Converters;

/// <summary>
/// Une una propiedad de enumeración con los botones de opción de una página: cada botón se marca cuando la
/// propiedad vale el nombre que lleva en el parámetro, y al marcarlo la fija a ese valor.
/// </summary>
public sealed class EnumMatchConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name && string.Equals(value.ToString(), name, StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // Al desmarcarse un botón no se escribe nada: el que se marca es el que fija el valor.
        if (value is not true || parameter is not string name)
            return Binding.DoNothing;

        var enumType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return Enum.Parse(enumType, name);
    }
}
