using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>
/// Medidas del contorno, la sombra y el espaciado que salen del estilo y del tamaño de fuente de la página. Son
/// funciones puras: el dibujo y las pruebas usan los mismos números.
/// </summary>
public static class TextLook
{
    /// <summary>Grosor mínimo del trazo, en píxeles del cuadro, mientras haya contorno.</summary>
    public const float MinStrokeWidth = 2f;

    /// <summary>Grosor del contorno; 0 si el estilo no lo quiere.</summary>
    public static float OutlineWidth(KaraokeStyle style, float fontSize)
    {
        var percent = StyleLimits.ClampOutlineWidth(style.OutlineWidth);
        if (percent <= 0)
            return 0f;

        return Math.Max(MinStrokeWidth, fontSize * (float)(percent / 100.0));
    }

    /// <summary>Color del contorno con su opacidad.</summary>
    public static SKColor OutlineColor(KaraokeStyle style) =>
        WithOpacity(style.OutlineColor, StyleLimits.ClampOutlineOpacity(style.OutlineOpacity));

    /// <summary>Distancia de la sombra hacia abajo y a la derecha; 0 si no hay sombra.</summary>
    public static float ShadowOffset(KaraokeStyle style, float fontSize) =>
        fontSize * (float)(StyleLimits.ClampShadowOffset(style.ShadowOffset) / 100.0);

    /// <summary>Desviación del desenfoque de la sombra: la mitad de su radio.</summary>
    public static float ShadowSigma(KaraokeStyle style, float fontSize) =>
        fontSize * (float)(StyleLimits.ClampShadowBlur(style.ShadowBlur) / 100.0) / 2f;

    /// <summary>Color de la sombra con su opacidad.</summary>
    public static SKColor ShadowColor(KaraokeStyle style) =>
        WithOpacity(style.ShadowColor, StyleLimits.ClampShadowOpacity(style.ShadowOpacity));

    /// <summary>Espacio extra tras cada carácter, en píxeles del cuadro.</summary>
    public static float LetterSpacing(KaraokeStyle style, float fontSize) =>
        fontSize * (float)(StyleLimits.ClampLetterSpacing(style.LetterSpacing) / 100.0);

    /// <summary>Factor que multiplica el avance del espacio de la fuente entre dos palabras.</summary>
    public static float WordGapFactor(KaraokeStyle style) =>
        (float)(StyleLimits.ClampWordSpacing(style.WordSpacing) / 100.0);

    /// <summary>El texto tal como se mide y se dibuja: en mayúsculas si el estilo lo pide, sin tocar el original.</summary>
    public static string Display(KaraokeStyle style, string text) =>
        style.TextCase == TextCase.Upper ? text.ToUpperInvariant() : text;

    private static SKColor WithOpacity(RgbColor color, double percent) =>
        new(color.R, color.G, color.B, (byte)Math.Round(percent * 255 / 100));
}
