using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using FurSing.App.Resources;
using FurSing.Core.Model;

namespace FurSing.App.Controls;

/// <summary>
/// Un color <c>#RRGGBB</c>: una muestra, un cuadro de texto para escribirlo y una fila de colores
/// de uso común. Un texto que no es un color se descarta y el cuadro vuelve a mostrar el vigente.
/// </summary>
public sealed class ColorField : UserControl
{
    private static readonly string[] Presets =
    [
        "#FFFFFF", "#FFE600", "#FF3B30", "#FF9500", "#34C759", "#00B8FF", "#AF52DE", "#000000",
    ];

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(string), typeof(ColorField),
        new FrameworkPropertyMetadata("#FFFFFF", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((ColorField)d).ShowColor()));

    public static readonly DependencyProperty ShowPresetsProperty = DependencyProperty.Register(
        nameof(ShowPresets), typeof(bool), typeof(ColorField),
        new PropertyMetadata(true, (d, e) => ((ColorField)d).ShowPresetRow((bool)e.NewValue)));

    private readonly WrapPanel _presets = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _box = new() { MaxLength = 9, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly Border _swatch = new()
    {
        Width = 32,
        Height = 32,
        CornerRadius = new CornerRadius(4),
        BorderThickness = new Thickness(1),
        Margin = new Thickness(0, 0, 8, 0),
    };

    public ColorField()
    {
        _swatch.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        _box.ToolTip = Strings.ColorHexHint;
        AutomationProperties.SetName(_box, Strings.ColorHexHint);

        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_swatch, Dock.Left);
        row.Children.Add(_swatch);
        row.Children.Add(_box);

        foreach (var hex in Presets)
            _presets.Children.Add(CreatePreset(hex));

        var panel = new StackPanel();
        panel.Children.Add(row);
        panel.Children.Add(_presets);
        Content = panel;

        _box.KeyDown += OnBoxKeyDown;
        _box.LostFocus += (_, _) => Commit(_box.Text);
        Loaded += (_, _) =>
        {
            // El cuadro de texto lleva el identificador del control más «Box», como los demás cuadros de la ventana.
            var id = AutomationProperties.GetAutomationId(this);
            if (id.Length > 0)
                AutomationProperties.SetAutomationId(_box, id + "Box");
        };

        ShowColor();
    }

    /// <summary>Color en formato <c>#RRGGBB</c>.</summary>
    public string Color
    {
        get => (string)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    /// <summary>Con <c>false</c> solo se ve la muestra y el cuadro de texto: cabe en una columna estrecha.</summary>
    public bool ShowPresets
    {
        get => (bool)GetValue(ShowPresetsProperty);
        set => SetValue(ShowPresetsProperty, value);
    }

    private void ShowPresetRow(bool visible)
    {
        _presets.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        // En una columna estrecha la muestra se acerca al cuadro de texto.
        _swatch.Margin = new Thickness(0, 0, visible ? 8 : 4, 0);
    }

    private Button CreatePreset(string hex)
    {
        var button = new Button
        {
            Width = 22,
            Height = 22,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 6, 6),
            ToolTip = hex,
            Background = new SolidColorBrush(ToMediaColor(hex)),
            Focusable = false,
        };
        AutomationProperties.SetName(button, hex);
        button.Click += (_, _) => Commit(hex);
        return button;
    }

    private void OnBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        Commit(_box.Text);
        _box.SelectAll();
        e.Handled = true;
    }

    /// <summary>Entrega el texto al origen del enlace y vuelve a leer lo que este aceptó.</summary>
    private void Commit(string text)
    {
        SetCurrentValue(ColorProperty, text);
        BindingOperations.GetBindingExpression(this, ColorProperty)?.UpdateTarget();
        ShowColor();
    }

    private void ShowColor()
    {
        var color = Color ?? "";
        _box.Text = color;
        _swatch.Background = new SolidColorBrush(ToMediaColor(color));
    }

    private static System.Windows.Media.Color ToMediaColor(string text) =>
        RgbColor.TryParse(text, out var rgb)
            ? System.Windows.Media.Color.FromRgb(rgb.R, rgb.G, rgb.B)
            : Colors.Transparent;
}
