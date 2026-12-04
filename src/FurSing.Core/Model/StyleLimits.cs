namespace FurSing.Core.Model;

/// <summary>
/// Límites de los valores numéricos del estilo. Un proyecto editado a mano puede traer valores
/// disparatados; con estos límites ni la interfaz ni el dibujo tienen que defenderse por su cuenta.
/// </summary>
public static class StyleLimits
{
    public const double MinFontSize = 16;
    public const double MaxFontSize = 200;
    public const double DefaultFontSize = 64;

    public const double MinLineSpacing = 0.8;
    public const double MaxLineSpacing = 3.0;
    public const double DefaultLineSpacing = 1.2;

    public const int MinLinesToDisplay = 1;
    public const int MaxLinesToDisplay = 4;

    public const double MinLetterSpacing = -5;
    public const double MaxLetterSpacing = 50;

    public const double MinWordSpacing = 50;
    public const double MaxWordSpacing = 300;

    public const double MinPercent = 0;
    public const double MaxPercent = 100;

    public const double MinOutlineWidth = 0;
    public const double MaxOutlineWidth = 20;

    public const double MinShadowOffset = 0;
    public const double MaxShadowOffset = 20;

    public const double MinShadowBlur = 0;
    public const double MaxShadowBlur = 20;

    public const double MinVerticalMargin = 0;
    public const double MaxVerticalMargin = 40;

    public const int MinTransitionMs = 0;
    public const int MaxTransitionMs = 2000;
    public const int DefaultTransitionMs = 300;

    public const int MaxBackgroundImages = 50;

    public const double MinSlideSeconds = 2;
    public const double MaxSlideSeconds = 60;
    public const double DefaultSlideSeconds = 8;

    public const int MinSlideTransitionMs = 0;
    public const int MaxSlideTransitionMs = 3000;
    public const int DefaultSlideTransitionMs = 800;

    public const double MinBackgroundDim = 0;
    public const double MaxBackgroundDim = 80;

    public const double MinReactiveStrength = 0;
    public const double MaxReactiveStrength = 100;
    public const double DefaultReactiveStrength = 50;

    public const int MinTitleCardDurationMs = 1000;
    public const int MaxTitleCardDurationMs = 15000;
    public const int DefaultTitleCardDurationMs = 4000;

    /// <summary>Tamaño de fuente dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampFontSize(double value) =>
        double.IsNaN(value) ? DefaultFontSize : Math.Clamp(value, MinFontSize, MaxFontSize);

    /// <summary>Interlineado dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampLineSpacing(double value) =>
        double.IsNaN(value) ? DefaultLineSpacing : Math.Clamp(value, MinLineSpacing, MaxLineSpacing);

    /// <summary>Número de frases visibles dentro de sus límites.</summary>
    public static int ClampLinesToDisplay(int value) => Math.Clamp(value, MinLinesToDisplay, MaxLinesToDisplay);

    /// <summary>Espaciado entre letras dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampLetterSpacing(double value) =>
        double.IsNaN(value) ? 0 : Math.Clamp(value, MinLetterSpacing, MaxLetterSpacing);

    /// <summary>Espaciado entre palabras dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampWordSpacing(double value) =>
        double.IsNaN(value) ? 100 : Math.Clamp(value, MinWordSpacing, MaxWordSpacing);

    /// <summary>Opacidad del contorno dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampOutlineOpacity(double value) =>
        double.IsNaN(value) ? 80 : Math.Clamp(value, MinPercent, MaxPercent);

    /// <summary>Grosor del contorno dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampOutlineWidth(double value) =>
        double.IsNaN(value) ? 8 : Math.Clamp(value, MinOutlineWidth, MaxOutlineWidth);

    /// <summary>Opacidad de la sombra dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampShadowOpacity(double value) =>
        double.IsNaN(value) ? 60 : Math.Clamp(value, MinPercent, MaxPercent);

    /// <summary>Distancia de la sombra dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampShadowOffset(double value) =>
        double.IsNaN(value) ? 0 : Math.Clamp(value, MinShadowOffset, MaxShadowOffset);

    /// <summary>Desenfoque de la sombra dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampShadowBlur(double value) =>
        double.IsNaN(value) ? 0 : Math.Clamp(value, MinShadowBlur, MaxShadowBlur);

    /// <summary>Margen vertical dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampVerticalMargin(double value) =>
        double.IsNaN(value) ? 6 : Math.Clamp(value, MinVerticalMargin, MaxVerticalMargin);

    /// <summary>Duración de cada transición de página dentro de sus límites.</summary>
    public static int ClampTransitionMs(int value) => Math.Clamp(value, MinTransitionMs, MaxTransitionMs);

    /// <summary>Segundos por imagen dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampSlideSeconds(double value) =>
        double.IsNaN(value) ? DefaultSlideSeconds : Math.Clamp(value, MinSlideSeconds, MaxSlideSeconds);

    /// <summary>Duración del fundido entre imágenes dentro de sus límites.</summary>
    public static int ClampSlideTransitionMs(int value) => Math.Clamp(value, MinSlideTransitionMs, MaxSlideTransitionMs);

    /// <summary>Oscurecimiento del fondo dentro de sus límites; un valor que no es un número pasa a ser 0.</summary>
    public static double ClampBackgroundDim(double value) =>
        double.IsNaN(value) ? 0 : Math.Clamp(value, MinBackgroundDim, MaxBackgroundDim);

    /// <summary>Intensidad del fondo reactivo dentro de sus límites; un valor que no es un número pasa a ser el predeterminado.</summary>
    public static double ClampReactiveStrength(double value) =>
        double.IsNaN(value) ? DefaultReactiveStrength : Math.Clamp(value, MinReactiveStrength, MaxReactiveStrength);

    /// <summary>Duración de la tarjeta de título dentro de sus límites.</summary>
    public static int ClampTitleCardDurationMs(int value) =>
        Math.Clamp(value, MinTitleCardDurationMs, MaxTitleCardDurationMs);

    /// <summary>Lleva a sus límites todos los valores numéricos de un estilo.</summary>
    public static void Clamp(KaraokeStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        style.FontSize = ClampFontSize(style.FontSize);
        style.LineSpacing = ClampLineSpacing(style.LineSpacing);
        style.LinesToDisplay = ClampLinesToDisplay(style.LinesToDisplay);
        style.LetterSpacing = ClampLetterSpacing(style.LetterSpacing);
        style.WordSpacing = ClampWordSpacing(style.WordSpacing);
        style.OutlineOpacity = ClampOutlineOpacity(style.OutlineOpacity);
        style.OutlineWidth = ClampOutlineWidth(style.OutlineWidth);
        style.ShadowOpacity = ClampShadowOpacity(style.ShadowOpacity);
        style.ShadowOffset = ClampShadowOffset(style.ShadowOffset);
        style.ShadowBlur = ClampShadowBlur(style.ShadowBlur);
        style.VerticalMargin = ClampVerticalMargin(style.VerticalMargin);
        style.TransitionMs = ClampTransitionMs(style.TransitionMs);
        style.SlideSeconds = ClampSlideSeconds(style.SlideSeconds);
        style.SlideTransitionMs = ClampSlideTransitionMs(style.SlideTransitionMs);
        style.BackgroundDim = ClampBackgroundDim(style.BackgroundDim);
        style.ReactiveStrength = ClampReactiveStrength(style.ReactiveStrength);

        // Una lista puesta desde código puede traer entradas vacías o de más; el archivo las descarta igual.
        style.BackgroundImages = [.. style.BackgroundImages.Where(path => !string.IsNullOrEmpty(path)).Take(MaxBackgroundImages)];
    }
}
