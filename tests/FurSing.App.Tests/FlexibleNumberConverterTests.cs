using System.Globalization;
using System.Windows;
using FurSing.App.Converters;

namespace FurSing.App.Tests;

public sealed class FlexibleNumberConverterTests
{
    private readonly FlexibleNumberConverter _converter = new();

    [Theory]
    [InlineData("es-ES", "1,2", 1.2)]
    [InlineData("es-ES", "1.2", 1.2)]
    [InlineData("en-US", "1,2", 1.2)]
    [InlineData("en-US", "1.2", 1.2)]
    [InlineData("en-US", "  64 ", 64)]
    [InlineData("es-ES", "-0,5", -0.5)]
    public void ConvertBack_accepts_comma_or_point_in_any_culture(string culture, string text, double expected)
    {
        var result = _converter.ConvertBack(text, typeof(double), null!, CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, Assert.IsType<double>(result));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1,2,3")]
    [InlineData("1.000,5")]
    [InlineData("NaN")]
    [InlineData("1e400")]
    public void ConvertBack_returns_unset_for_anything_that_is_not_a_number(string text)
    {
        var result = _converter.ConvertBack(text, typeof(double), null!, CultureInfo.GetCultureInfo("es-ES"));

        Assert.Same(DependencyProperty.UnsetValue, result);
    }

    [Theory]
    [InlineData("es-ES", 1.2, "1,2")]
    [InlineData("en-US", 1.2, "1.2")]
    [InlineData("es-ES", 64.0, "64")]
    [InlineData("en-US", 1.23456, "1.23")]
    public void Convert_shows_at_most_two_decimals_with_the_current_culture(string culture, double value, string expected)
    {
        Assert.Equal(expected, _converter.Convert(value, typeof(string), null!, CultureInfo.GetCultureInfo(culture)));
    }

    [Theory]
    [InlineData("es-ES", "300", 300)]
    [InlineData("es-ES", "299,6", 300)]
    [InlineData("en-US", "-5", -5)]
    public void ConvertBack_gives_a_rounded_integer_when_the_target_is_an_integer(string culture, string text, int expected)
    {
        var result = _converter.ConvertBack(text, typeof(int), null!, CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, Assert.IsType<int>(result));
    }

    [Fact]
    public void Convert_shows_an_integer_without_decimals()
    {
        Assert.Equal("500", _converter.Convert(500, typeof(string), null!, CultureInfo.GetCultureInfo("es-ES")));
    }

    [Fact]
    public void ConvertBack_accepts_the_number_a_slider_hands_over()
    {
        Assert.Equal(35.0, _converter.ConvertBack(35.0, typeof(double), null!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ConvertBack_rounds_the_slider_number_for_an_integer_target()
    {
        Assert.Equal(1235, Assert.IsType<int>(_converter.ConvertBack(1234.56, typeof(int), null!, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void ConvertBack_rejects_a_number_that_is_not_finite()
    {
        Assert.Same(DependencyProperty.UnsetValue, _converter.ConvertBack(double.NaN, typeof(double), null!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Convert_gives_a_slider_a_number_and_a_box_a_text()
    {
        Assert.Equal(20.0, _converter.Convert(20.0, typeof(double), null!, CultureInfo.GetCultureInfo("es-ES")));
        Assert.Equal(300.0, _converter.Convert(300, typeof(double), null!, CultureInfo.GetCultureInfo("es-ES")));
    }

    private sealed class Source : DependencyObject
    {
        public static readonly DependencyProperty AmountProperty =
            DependencyProperty.Register(nameof(Amount), typeof(double), typeof(Source), new PropertyMetadata(20.0));

        public double Amount
        {
            get => (double)GetValue(AmountProperty);
            set => SetValue(AmountProperty, value);
        }
    }

    [Fact]
    public void A_slider_bound_like_the_window_moves_the_source_and_follows_it()
    {
        double fromSlider = -1, sliderAfterSource = -1;
        var thread = new Thread(() =>
        {
            var source = new Source();
            var slider = new System.Windows.Controls.Slider { Minimum = 0, Maximum = 80 };
            System.Windows.Data.BindingOperations.SetBinding(slider, System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                new System.Windows.Data.Binding(nameof(Source.Amount))
                {
                    Source = source,
                    Converter = _converter,
                    Mode = System.Windows.Data.BindingMode.TwoWay,
                });
            slider.Value = 55;
            fromSlider = source.Amount;
            source.Amount = 12;
            sliderAfterSource = slider.Value;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Equal(55.0, fromSlider);
        Assert.Equal(12.0, sliderAfterSource);
    }
}
