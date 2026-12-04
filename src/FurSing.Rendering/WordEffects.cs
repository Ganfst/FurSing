using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Efectos de palabra como función pura del efecto, los tiempos de la palabra y el instante.</summary>
public static class WordEffects
{
    /// <summary>El fundido del resaltado nunca tarda más que esto.</summary>
    public const int MaxFadeMs = 400;

    /// <summary>Duración del salto de <see cref="WordEffect.Pop"/>.</summary>
    public const int PopMs = 220;

    /// <summary>Escala máxima del salto.</summary>
    public const double PopScale = 1.18;

    /// <summary>Grosor de la barra de <see cref="WordEffect.Underline"/>, como fracción del tamaño de fuente.</summary>
    public const double BarThickness = 0.08;

    /// <summary>
    /// Estado de una palabra en <paramref name="timeMs"/>. Una palabra sin sincronizar no se ilumina; después de su
    /// final lleva el resaltado entero con cualquier efecto.
    /// </summary>
    public static WordEffectState At(WordEffect effect, int? startMs, int? endMs, int timeMs)
    {
        if (startMs is not { } start || endMs is not { } end)
            return WordEffectState.Idle;

        var progress = Progress(start, end, timeMs);
        switch (effect)
        {
            case WordEffect.Wipe:
                return new WordEffectState(progress, 1, 1, 0);

            case WordEffect.Instant:
                return timeMs >= start ? new WordEffectState(1, 1, 1, 0) : WordEffectState.Idle;

            case WordEffect.Fade:
                if (timeMs < start)
                    return WordEffectState.Idle;
                var fade = Math.Min(end - start, MaxFadeMs);
                var opacity = fade <= 0 ? 1 : Math.Clamp((timeMs - start) / (double)fade, 0, 1);
                return new WordEffectState(1, opacity, 1, 0);

            case WordEffect.Pop:
                if (timeMs < start)
                    return WordEffectState.Idle;
                var age = timeMs - start;
                var scale = age < PopMs ? 1 + (PopScale - 1) * Math.Sin(Math.PI * age / PopMs) : 1;
                return new WordEffectState(1, 1, scale, 0);

            default:
                // La palabra conserva el color de texto hasta que termina; entonces cambia y la barra queda llena.
                return new WordEffectState(timeMs >= end && timeMs > start ? 1 : 0, 1, 1, progress);
        }
    }

    // Igual que LyricPager.GetProgress: 0 hasta el inicio, 1 desde el final, lineal entre medias.
    private static double Progress(int start, int end, int timeMs)
    {
        if (timeMs <= start)
            return 0;
        if (timeMs >= end)
            return 1;

        return (timeMs - start) / (double)(end - start);
    }
}
