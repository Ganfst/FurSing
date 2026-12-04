using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.App.Resources;
using FurSing.Core.Model;

namespace FurSing.App.ViewModels;

/// <summary>
/// Los ajustes de texto, contorno, sombra, posición, transiciones y portada que el motor de dibujo ya
/// tiene. Siguen el patrón de <c>MainViewModel.Style.cs</c>: se recortan a sus límites y cada cambio
/// marca el proyecto y repinta la vista previa.
/// </summary>
public sealed partial class MainViewModel
{
    private string _styleOutlineColor = "";
    private string _styleShadowColor = "";

    [ObservableProperty]
    private bool _styleBold;

    [ObservableProperty]
    private bool _styleItalic;

    /// <summary>Letra en mayúsculas (<see cref="TextCase.Upper"/>) o como se escribió.</summary>
    [ObservableProperty]
    private bool _styleUpperCase;

    [ObservableProperty]
    private double _styleLetterSpacing;

    [ObservableProperty]
    private double _styleWordSpacing;

    [ObservableProperty]
    private double _styleOutlineOpacity;

    [ObservableProperty]
    private double _styleOutlineWidth;

    [ObservableProperty]
    private double _styleShadowOpacity;

    [ObservableProperty]
    private double _styleShadowOffset;

    [ObservableProperty]
    private double _styleShadowBlur;

    [ObservableProperty]
    private VerticalPosition _styleVerticalPosition;

    [ObservableProperty]
    private double _styleVerticalMargin;

    [ObservableProperty]
    private PageTransition _stylePageIn;

    [ObservableProperty]
    private PageTransition _stylePageOut;

    [ObservableProperty]
    private int _styleTransitionMs;

    [ObservableProperty]
    private WordEffect _styleWordEffect;

    [ObservableProperty]
    private bool _titleCardEnabled;

    [ObservableProperty]
    private bool _titleCardShowArtist;

    [ObservableProperty]
    private bool _titleCardShowAlbum;

    /// <summary>Duración de la portada en segundos, de 1 a 15.</summary>
    [ObservableProperty]
    private double _titleCardSeconds;

    /// <summary>Color del contorno, <c>#RRGGBB</c>. Un texto no válido se rechaza y se conserva el anterior.</summary>
    public string StyleOutlineColor
    {
        get => _styleOutlineColor;
        set => SetColor(ref _styleOutlineColor, value, nameof(StyleOutlineColor), color => _document.Project.Style.OutlineColor = color);
    }

    /// <summary>Color de la sombra, <c>#RRGGBB</c>. Un texto no válido se rechaza y se conserva el anterior.</summary>
    public string StyleShadowColor
    {
        get => _styleShadowColor;
        set => SetColor(ref _styleShadowColor, value, nameof(StyleShadowColor), color => _document.Project.Style.ShadowColor = color);
    }

    public IReadOnlyList<ChoiceOption<VerticalPosition>> VerticalPositions { get; } =
    [
        new(VerticalPosition.Top, Strings.VerticalTop),
        new(VerticalPosition.Middle, Strings.VerticalMiddle),
        new(VerticalPosition.Bottom, Strings.VerticalBottom),
    ];

    public IReadOnlyList<ChoiceOption<PageTransition>> PageTransitions { get; } =
    [
        new(PageTransition.None, Strings.TransitionNone),
        new(PageTransition.Fade, Strings.TransitionFade),
        new(PageTransition.SlideUp, Strings.TransitionSlideUp),
        new(PageTransition.SlideDown, Strings.TransitionSlideDown),
        new(PageTransition.Zoom, Strings.TransitionZoom),
    ];

    public IReadOnlyList<ChoiceOption<WordEffect>> WordEffects { get; } =
    [
        new(WordEffect.Wipe, Strings.WordEffectWipe),
        new(WordEffect.Instant, Strings.WordEffectInstant),
        new(WordEffect.Fade, Strings.WordEffectFade),
        new(WordEffect.Pop, Strings.WordEffectPop),
        new(WordEffect.Underline, Strings.WordEffectUnderline),
    ];

    partial void OnStyleBoldChanged(bool value) => WriteStyle(style => style.Bold == value, style => style.Bold = value);

    partial void OnStyleItalicChanged(bool value) => WriteStyle(style => style.Italic == value, style => style.Italic = value);

    partial void OnStyleUpperCaseChanged(bool value)
    {
        var textCase = value ? TextCase.Upper : TextCase.AsTyped;
        WriteStyle(style => style.TextCase == textCase, style => style.TextCase = textCase);
    }

    partial void OnStyleLetterSpacingChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampLetterSpacing(value), clamped => StyleLetterSpacing = clamped))
            return;

        WriteStyle(style => style.LetterSpacing == value, style => style.LetterSpacing = value);
    }

    partial void OnStyleWordSpacingChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampWordSpacing(value), clamped => StyleWordSpacing = clamped))
            return;

        WriteStyle(style => style.WordSpacing == value, style => style.WordSpacing = value);
    }

    partial void OnStyleOutlineOpacityChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampOutlineOpacity(value), clamped => StyleOutlineOpacity = clamped))
            return;

        WriteStyle(style => style.OutlineOpacity == value, style => style.OutlineOpacity = value);
    }

    partial void OnStyleOutlineWidthChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampOutlineWidth(value), clamped => StyleOutlineWidth = clamped))
            return;

        WriteStyle(style => style.OutlineWidth == value, style => style.OutlineWidth = value);
    }

    partial void OnStyleShadowOpacityChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampShadowOpacity(value), clamped => StyleShadowOpacity = clamped))
            return;

        WriteStyle(style => style.ShadowOpacity == value, style => style.ShadowOpacity = value);
    }

    partial void OnStyleShadowOffsetChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampShadowOffset(value), clamped => StyleShadowOffset = clamped))
            return;

        WriteStyle(style => style.ShadowOffset == value, style => style.ShadowOffset = value);
    }

    partial void OnStyleShadowBlurChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampShadowBlur(value), clamped => StyleShadowBlur = clamped))
            return;

        WriteStyle(style => style.ShadowBlur == value, style => style.ShadowBlur = value);
    }

    partial void OnStyleVerticalPositionChanged(VerticalPosition value) =>
        WriteStyle(style => style.VerticalPosition == value, style => style.VerticalPosition = value);

    partial void OnStyleVerticalMarginChanged(double value)
    {
        if (!IsWithinLimits(value, StyleLimits.ClampVerticalMargin(value), clamped => StyleVerticalMargin = clamped))
            return;

        WriteStyle(style => style.VerticalMargin == value, style => style.VerticalMargin = value);
    }

    partial void OnStylePageInChanged(PageTransition value) =>
        WriteStyle(style => style.PageIn == value, style => style.PageIn = value);

    partial void OnStylePageOutChanged(PageTransition value) =>
        WriteStyle(style => style.PageOut == value, style => style.PageOut = value);

    partial void OnStyleTransitionMsChanged(int value)
    {
        var clamped = StyleLimits.ClampTransitionMs(value);
        if (clamped != value)
        {
            StyleTransitionMs = clamped;
            return;
        }

        WriteStyle(style => style.TransitionMs == value, style => style.TransitionMs = value);
    }

    partial void OnStyleWordEffectChanged(WordEffect value) =>
        WriteStyle(style => style.WordEffect == value, style => style.WordEffect = value);

    partial void OnTitleCardEnabledChanged(bool value) =>
        WriteTitleCard(card => card.Enabled == value, card => card.Enabled = value);

    partial void OnTitleCardShowArtistChanged(bool value) =>
        WriteTitleCard(card => card.ShowArtist == value, card => card.ShowArtist = value);

    partial void OnTitleCardShowAlbumChanged(bool value) =>
        WriteTitleCard(card => card.ShowAlbum == value, card => card.ShowAlbum = value);

    partial void OnTitleCardSecondsChanged(double value)
    {
        var durationMs = StyleLimits.ClampTitleCardDurationMs(double.IsNaN(value) ? StyleLimits.DefaultTitleCardDurationMs : (int)Math.Round(Math.Clamp(value, -1, 100) * 1000));
        var clamped = durationMs / 1000.0;
        if (clamped != value)
        {
            TitleCardSeconds = clamped;
            return;
        }

        WriteTitleCard(card => card.DurationMs == durationMs, card => card.DurationMs = durationMs);
    }

    /// <summary>
    /// Devuelve <c>true</c> si el valor ya está dentro de sus límites. Si no, vuelve a asignar el valor
    /// recortado (que es el que se guarda) y devuelve <c>false</c>.
    /// </summary>
    private static bool IsWithinLimits(double value, double clamped, Action<double> assign)
    {
        if (clamped == value)
            return true;

        assign(clamped);
        return false;
    }

    private void WriteTitleCard(Func<TitleCard, bool> alreadyHasValue, Action<TitleCard> write)
    {
        if (_isApplyingProject || alreadyHasValue(_document.Project.TitleCard))
            return;

        write(_document.Project.TitleCard);
        _document.MarkDirty();
        StyleVersion++;
    }

    /// <summary>Copia estos ajustes del proyecto recién puesto a las propiedades. Quien llama ya activó <c>_isApplyingProject</c>.</summary>
    private void ApplyStyleEffects(KaraokeStyle style, TitleCard card)
    {
        StyleBold = style.Bold;
        StyleItalic = style.Italic;
        StyleUpperCase = style.TextCase == TextCase.Upper;
        StyleLetterSpacing = style.LetterSpacing;
        StyleWordSpacing = style.WordSpacing;
        StyleOutlineColor = style.OutlineColor.ToString();
        StyleOutlineOpacity = style.OutlineOpacity;
        StyleOutlineWidth = style.OutlineWidth;
        StyleShadowColor = style.ShadowColor.ToString();
        StyleShadowOpacity = style.ShadowOpacity;
        StyleShadowOffset = style.ShadowOffset;
        StyleShadowBlur = style.ShadowBlur;
        StyleVerticalPosition = style.VerticalPosition;
        StyleVerticalMargin = style.VerticalMargin;
        StylePageIn = style.PageIn;
        StylePageOut = style.PageOut;
        StyleTransitionMs = style.TransitionMs;
        StyleWordEffect = style.WordEffect;

        TitleCardEnabled = card.Enabled;
        TitleCardShowArtist = card.ShowArtist;
        TitleCardShowAlbum = card.ShowAlbum;
        TitleCardSeconds = card.DurationMs / 1000.0;
    }
}
