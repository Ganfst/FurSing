using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Transiciones de página como funciones puras de los tiempos de la página. No usa tipos de SkiaSharp.</summary>
public static class PageTransitions
{
    /// <summary>Recorrido vertical de los deslizamientos, como fracción de una fila.</summary>
    public const double SlideRows = 0.6;

    /// <summary>Escala con la que empieza (o termina) el zoom.</summary>
    public const double ZoomFrom = 0.85;

    /// <summary>
    /// Duración efectiva de cada transición: la del estilo, o un tercio del tiempo visible si la página es más
    /// corta que tres veces esa duración, de modo que la entrada y la salida nunca se pisan.
    /// </summary>
    public static int DurationMs(int transitionMs, int showMs, int hideMs)
    {
        var d = StyleLimits.ClampTransitionMs(transitionMs);
        var visible = Math.Max(0, hideMs - showMs);
        return visible < 3L * d ? visible / 3 : d;
    }

    /// <summary>
    /// Estado de la página en <paramref name="timeMs"/>. La entrada usa una curva de frenado (rápida al principio) y la
    /// salida una de aceleración, así que el avance <c>p</c> va de 0 a 1 y de 1 a 0 sin tirones en el extremo quieto.
    /// </summary>
    public static PageTransitionState At(
        PageTransition pageIn, PageTransition pageOut, int transitionMs, int showMs, int hideMs, int timeMs)
    {
        var d = DurationMs(transitionMs, showMs, hideMs);
        if (d <= 0)
            return PageTransitionState.Identity;

        if (timeMs < showMs + d)
        {
            var u = Math.Clamp((timeMs - showMs) / (double)d, 0, 1);
            return Apply(pageIn, 1 - (1 - u) * (1 - u), entering: true);
        }

        if (timeMs >= hideMs - d)
        {
            var u = Math.Clamp((timeMs - (hideMs - d)) / (double)d, 0, 1);
            return Apply(pageOut, 1 - u * u, entering: false);
        }

        return PageTransitionState.Identity;
    }

    // Al entrar, SlideUp sube hasta su sitio (parte más abajo); al salir sigue subiendo mientras se desvanece.
    private static PageTransitionState Apply(PageTransition kind, double p, bool entering)
    {
        var away = 1 - p;
        return kind switch
        {
            PageTransition.Fade => new PageTransitionState(p, 0, 1),
            PageTransition.SlideUp => new PageTransitionState(p, (entering ? 1 : -1) * away * SlideRows, 1),
            PageTransition.SlideDown => new PageTransitionState(p, (entering ? -1 : 1) * away * SlideRows, 1),
            PageTransition.Zoom => new PageTransitionState(p, 0, ZoomFrom + (1 - ZoomFrom) * p),
            _ => PageTransitionState.Identity,
        };
    }
}
