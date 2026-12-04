using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Model;
using FurSing.Rendering;

namespace FurSing.App.ViewModels;

/// <summary>El estilo del karaoke (fuente, colores, fondo) y lo que la vista previa necesita de él.</summary>
public sealed partial class MainViewModel
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png"];

    private IReadOnlyList<string>? _fontFamilies;
    private string _styleTextColor = "";
    private string _styleHighlightColor = "";

    /// <summary>Cambia con cada ajuste del estilo, para que la vista previa se repinte.</summary>
    [ObservableProperty]
    private int _styleVersion;

    [ObservableProperty]
    private string _styleFontFamily = "";

    [ObservableProperty]
    private double _styleFontSize;

    [ObservableProperty]
    private double _styleLineSpacing;

    [ObservableProperty]
    private LyricsAlignment _styleAlignment;

    [ObservableProperty]
    private int _styleLinesToDisplay;

    /// <summary>Color de la letra sin cantar, <c>#RRGGBB</c>. Un texto no válido se rechaza y se conserva el anterior.</summary>
    public string StyleTextColor
    {
        get => _styleTextColor;
        set => SetColor(ref _styleTextColor, value, nameof(StyleTextColor), color => _document.Project.Style.TextColor = color);
    }

    /// <summary>Color de la letra ya cantada, <c>#RRGGBB</c>. Un texto no válido se rechaza y se conserva el anterior.</summary>
    public string StyleHighlightColor
    {
        get => _styleHighlightColor;
        set => SetColor(ref _styleHighlightColor, value, nameof(StyleHighlightColor), color => _document.Project.Style.HighlightColor = color);
    }

    /// <summary>El estilo del proyecto abierto, tal como lo dibuja la vista previa.</summary>
    public KaraokeStyle PreviewStyle => _document.Project.Style;

    /// <summary>El proyecto abierto, para que la vista previa dibuje también la tarjeta de título.</summary>
    public KaraokeProject PreviewProject => _document.Project;

    /// <summary>Nombre del archivo de fondo, o «Fondo predeterminado».</summary>
    public string BackgroundName => _document.Project.Style.Background is { Length: > 0 } path
        ? Path.GetFileName(path)
        : Strings.BackgroundDefault;

    /// <summary>El proyecto tiene una imagen de fondo elegida (aunque el archivo falte).</summary>
    public bool HasBackground => !string.IsNullOrEmpty(_document.Project.Style.Background);

    /// <summary>Familias de fuentes instaladas. Se leen una sola vez, la primera vez que se piden.</summary>
    /// <remarks>Siempre incluye la fuente actual del proyecto, aunque no esté instalada, para que el cuadro la muestre.</remarks>
    public IReadOnlyList<string> FontFamilies => _fontFamilies ??= WithFont(FontCatalog.GetInstalledFamilies(), StyleFontFamily);

    public IReadOnlyList<AlignmentOption> Alignments { get; } =
    [
        new(LyricsAlignment.Left, Strings.AlignLeft),
        new(LyricsAlignment.Center, Strings.AlignCenter),
        new(LyricsAlignment.Right, Strings.AlignRight),
    ];

    /// <summary>Valores posibles de «Líneas visibles».</summary>
    public IReadOnlyList<int> LinesToDisplayOptions { get; } =
        Enumerable.Range(StyleLimits.MinLinesToDisplay, StyleLimits.MaxLinesToDisplay - StyleLimits.MinLinesToDisplay + 1).ToArray();

    partial void OnStyleFontFamilyChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        WriteStyle(style => style.FontFamily == value, style => style.FontFamily = value);
    }

    partial void OnStyleFontSizeChanged(double value)
    {
        var clamped = StyleLimits.ClampFontSize(value);
        if (clamped != value)
        {
            // Se vuelve a entrar con el valor ya recortado, que es el que se guarda.
            StyleFontSize = clamped;
            return;
        }

        WriteStyle(style => style.FontSize == value, style => style.FontSize = value);
    }

    partial void OnStyleLineSpacingChanged(double value)
    {
        var clamped = StyleLimits.ClampLineSpacing(value);
        if (clamped != value)
        {
            StyleLineSpacing = clamped;
            return;
        }

        WriteStyle(style => style.LineSpacing == value, style => style.LineSpacing = value);
    }

    partial void OnStyleAlignmentChanged(LyricsAlignment value) => WriteStyle(style => style.Alignment == value, style => style.Alignment = value);

    partial void OnStyleLinesToDisplayChanged(int value)
    {
        var clamped = StyleLimits.ClampLinesToDisplay(value);
        if (clamped != value)
        {
            StyleLinesToDisplay = clamped;
            return;
        }

        WriteStyle(style => style.LinesToDisplay == value, style => style.LinesToDisplay = value);
    }

    private void SetColor(ref string field, string? text, string propertyName, Action<RgbColor> write)
    {
        var candidate = text?.Trim() ?? "";
        if (candidate.Length > 0 && candidate[0] != '#')
            candidate = "#" + candidate;

        if (!RgbColor.TryParse(candidate, out var color))
        {
            // El cuadro de texto vuelve a mostrar el color que sigue vigente.
            OnPropertyChanged(propertyName);
            return;
        }

        var normalized = color.ToString();
        var changed = field != normalized;
        field = normalized;
        OnPropertyChanged(propertyName);

        // Un texto como «ff0000» se acepta y se muestra normalizado aunque el color no cambie.
        if (changed)
            WriteStyle(_ => write(color));
    }

    /// <summary>Escribe un ajuste en el proyecto, lo marca como modificado y avisa a la vista previa.</summary>
    private void WriteStyle(Action<KaraokeStyle> write) => WriteStyle(_ => false, write);

    /// <summary>Como <see cref="WriteStyle(Action{KaraokeStyle})"/>, pero no hace nada si el estilo ya tiene el valor.</summary>
    private void WriteStyle(Func<KaraokeStyle, bool> alreadyHasValue, Action<KaraokeStyle> write)
    {
        if (_isApplyingProject || alreadyHasValue(_document.Project.Style))
            return;

        write(_document.Project.Style);
        _document.MarkDirty();
        StyleVersion++;
    }

    /// <summary>
    /// Copia el estilo del proyecto recién puesto a las propiedades, sin marcarlo como modificado,
    /// y prepara su fondo.
    /// </summary>
    private void ApplyStyle(KaraokeStyle style)
    {
        StyleLimits.Clamp(style);

        _isApplyingProject = true;
        try
        {
            StyleFontFamily = style.FontFamily;
            StyleFontSize = style.FontSize;
            StyleLineSpacing = style.LineSpacing;
            StyleAlignment = style.Alignment;
            StyleLinesToDisplay = style.LinesToDisplay;
            StyleTextColor = style.TextColor.ToString();
            StyleHighlightColor = style.HighlightColor.ToString();
            ApplyStyleEffects(style, _document.Project.TitleCard);
            StyleBackgroundMode = style.BackgroundMode;
            StyleSlideSeconds = style.SlideSeconds;
            StyleSlideTransitionMs = style.SlideTransitionMs;
            StyleBackgroundDim = style.BackgroundDim;
            StyleBackgroundReactive = style.BackgroundReactive;
            StyleReactiveStrength = style.ReactiveStrength;
        }
        finally
        {
            _isApplyingProject = false;
        }

        if (_fontFamilies is not null && !_fontFamilies.Contains(style.FontFamily, StringComparer.OrdinalIgnoreCase))
        {
            _fontFamilies = WithFont(_fontFamilies, style.FontFamily);
            OnPropertyChanged(nameof(FontFamilies));
        }

        ApplyBackground(style);
        StyleVersion++;
        OnPropertyChanged(nameof(PreviewStyle));
        OnPropertyChanged(nameof(PreviewProject));
    }

    /// <summary>La lista con la fuente añadida en su posición ordenada, si no estaba.</summary>
    private static IReadOnlyList<string> WithFont(IReadOnlyList<string> families, string font)
    {
        if (string.IsNullOrWhiteSpace(font) || families.Contains(font, StringComparer.OrdinalIgnoreCase))
            return families;

        var list = families.ToList();
        var index = list.FindIndex(f => StringComparer.CurrentCultureIgnoreCase.Compare(f, font) > 0);
        list.Insert(index < 0 ? list.Count : index, font);
        return list;
    }

    private static bool IsImageFile(string path) =>
        ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
