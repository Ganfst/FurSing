using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Cuándo se ve la tarjeta de título y con qué opacidad. Es puro: no usa tipos de SkiaSharp.</summary>
public static class TitleCardTiming
{
    /// <summary>Duración de la aparición y de la desaparición.</summary>
    public const int FadeMs = 400;

    /// <summary>La tarjeta termina este tiempo antes de que aparezca la primera página.</summary>
    public const int GapBeforeLyricsMs = 200;

    /// <summary>Con menos tiempo que este no se dibuja.</summary>
    public const int MinVisibleMs = 1000;

    /// <summary>
    /// Instante en que termina la tarjeta (empieza en 0), o <c>null</c> si no se dibuja: está desactivada, el título
    /// está en blanco o no queda sitio antes de la primera página.
    /// </summary>
    public static int? EndMs(TitleCard card, string? title, IReadOnlyList<LyricPage> pages)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(pages);

        if (!card.Enabled || string.IsNullOrWhiteSpace(title))
            return null;

        var end = StyleLimits.ClampTitleCardDurationMs(card.DurationMs);
        foreach (var page in pages)
            end = Math.Min(end, page.ShowMs - GapBeforeLyricsMs);

        return end < MinVisibleMs ? null : end;
    }

    /// <summary>Opacidad de la tarjeta en <paramref name="timeMs"/>: 0 fuera de [0, fin), plena desde el instante 0 y con rampa lineal solo al final.</summary>
    public static double Opacity(int timeMs, int endMs)
    {
        if (timeMs < 0 || timeMs >= endMs)
            return 0;

        // Sin subida: en el instante 0 (donde se queda un proyecto nuevo y de donde sale la miniatura) ya se ve entera.
        return Math.Min(1.0, (endMs - timeMs) / (double)FadeMs);
    }
}
