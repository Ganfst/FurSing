using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Posiciones de las líneas de la tarjeta de título. Es puro: el ancho del texto lo da una función.</summary>
public static class TitleCardLayout
{
    /// <summary>Tamaño del título respecto al de la letra.</summary>
    public const double TitleScale = 1.25;

    /// <summary>Tamaño del artista respecto al de la letra.</summary>
    public const double ArtistScale = 0.75;

    /// <summary>Tamaño del álbum respecto al de la letra.</summary>
    public const double AlbumScale = 0.6;

    /// <summary>Hasta aquí se encoge una entrada para que quepa en una sola línea; por debajo se parte en dos.</summary>
    public const double MinOneLineShrink = 0.7;

    private const int MaxBlockPasses = 8;

    /// <summary>
    /// Centra el bloque en el cuadro. Cada entrada se coloca por su cuenta: en una línea si cabe, encogida hasta el 70 %
    /// si así cabe y, si no, partida en dos en el espacio que deja las mitades más parecidas, con un mismo tamaño para
    /// las dos. Lo que aún no cabe sigue encogiéndose, porque nada de la tarjeta puede salirse de los márgenes. El
    /// bloque no pasa del 90 % del alto: si pasa, todas las líneas se escalan por igual y el ajuste se repite con ese
    /// factor.
    /// </summary>
    /// <param name="entries">Texto de cada entrada y su tamaño relativo, de arriba abajo.</param>
    /// <param name="measure">Ancho de un texto con un tamaño de fuente: <c>(texto, tamaño) → ancho</c>.</param>
    public static IReadOnlyList<TitleCardLine> Compute(
        IReadOnlyList<(string Text, double Scale)> entries,
        KaraokeStyle style,
        int width,
        int height,
        Func<string, float, float> measure)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(measure);

        if (entries.Count == 0)
            return [];

        var baseSize = StyleLimits.ClampFontSize(style.FontSize) * height / 1080.0;
        var spacing = StyleLimits.ClampLineSpacing(style.LineSpacing);
        var usable = width * (1 - 2 * FrameLayout.MarginFraction);
        var limit = 0.9 * height;

        // El primer factor sale del bloque con una línea por entrada y sin encoger, como siempre; después se corrige
        // con la altura real, que cambia al partir entradas.
        var nominal = 0.0;
        foreach (var entry in entries)
            nominal += baseSize * entry.Scale * spacing;
        var factor = nominal > limit ? limit / nominal : 1.0;

        List<(string Text, float Size)> rows = [];
        for (var pass = 0; pass < MaxBlockPasses; pass++)
        {
            rows = Fit(entries, baseSize, factor, usable, measure);
            var block = 0.0;
            foreach (var row in rows)
                block += row.Size * spacing;
            if (block <= limit * (1 + 1e-9))
                break;
            factor *= limit / block;

            // Si tras varios intentos aún sobra (el ancho manda más que el factor), basta escalar lo ya ajustado: más
            // pequeño siempre cabe.
            if (pass == MaxBlockPasses - 1)
                rows = [.. rows.Select(row => (row.Text, (float)(row.Size * limit / block)))];
        }

        var total = 0f;
        foreach (var row in rows)
            total += (float)(row.Size * spacing);

        var top = (height - total) / 2f;
        var lines = new List<TitleCardLine>(rows.Count);
        foreach (var (text, size) in rows)
        {
            var rowHeight = (float)(size * spacing);
            lines.Add(new TitleCardLine(text, size, (width - measure(text, size)) / 2f, top, rowHeight));
            top += rowHeight;
        }

        return lines;
    }

    private static List<(string Text, float Size)> Fit(
        IReadOnlyList<(string Text, double Scale)> entries, double baseSize, double factor, double usable, Func<string, float, float> measure)
    {
        var rows = new List<(string Text, float Size)>();
        foreach (var (text, scale) in entries)
        {
            var size = (float)(baseSize * scale * factor);
            var wide = measure(text, size);
            if (wide <= usable)
            {
                rows.Add((text, size));
                continue;
            }

            var shrunk = Shrink(text, size, usable, measure);
            if (shrunk >= size * MinOneLineShrink || Split(text, measure, size) is not { } halves)
            {
                rows.Add((text, shrunk));
                continue;
            }

            var shared = Math.Min(Shrink(halves.First, size, usable, measure), Shrink(halves.Second, size, usable, measure));
            rows.Add((halves.First, shared));
            rows.Add((halves.Second, shared));
        }

        return rows;
    }

    // Parte por el espacio que iguala más los anchos; nunca dentro de una palabra.
    private static (string First, string Second)? Split(string text, Func<string, float, float> measure, float size)
    {
        (string First, string Second)? best = null;
        var bestGap = float.MaxValue;
        for (var i = 0; i < text.Length; i++)
        {
            if (!IsBreakingSpace(text[i]))
                continue;

            var first = text[..i].Trim();
            var second = text[(i + 1)..].Trim();
            if (first.Length == 0 || second.Length == 0)
                continue;

            var gap = Math.Abs(measure(first, size) - measure(second, size));
            if (gap < bestGap)
            {
                bestGap = gap;
                best = (first, second);
            }
        }

        return best;
    }

    // Los espacios de no separación existen para que el texto no se parta por ahí.
    private static bool IsBreakingSpace(char c) => char.IsWhiteSpace(c) && c is not (' ' or ' ' or ' ');

    // Mayor tamaño, sin pasar de size, con el que el texto cabe; se comprueba midiendo porque el ancho no tiene por qué ser lineal.
    private static float Shrink(string text, float size, double usable, Func<string, float, float> measure)
    {
        var wide = measure(text, size);
        if (wide <= usable)
            return size;

        var fitted = (float)(size * usable / wide);
        for (var i = 0; i < 200 && measure(text, fitted) > usable * (1 + 1e-6); i++)
            fitted *= 0.99f;

        return fitted;
    }
}
