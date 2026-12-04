using System.Globalization;
using System.Windows;
using FurSing.App.Converters;

namespace FurSing.App.Tests;

/// <summary>La línea que solo importa en un estado desaparece, sin dejar hueco, cuando su texto está vacío.</summary>
public sealed class NonEmptyTextToVisibilityConverterTests
{
    private static readonly NonEmptyTextToVisibilityConverter Converter = new();

    [Theory]
    [InlineData("Transcribiendo…", Visibility.Visible)]
    [InlineData("", Visibility.Collapsed)]
    [InlineData(null, Visibility.Collapsed)]
    public void Only_a_non_empty_text_is_visible(string? text, Visibility expected) =>
        Assert.Equal(expected, Converter.Convert(text!, typeof(Visibility), null!, CultureInfo.InvariantCulture));
}
