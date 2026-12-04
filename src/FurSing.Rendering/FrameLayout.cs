using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.Rendering;

/// <summary>Posiciones de las palabras de una página dentro del cuadro. Es puro: el ancho del texto lo da una función.</summary>
/// <param name="FontSize">Tamaño de fuente final de la página, en píxeles del cuadro.</param>
/// <param name="Lines">Frases colocadas, en el orden de la página.</param>
public sealed record FrameLayout(float FontSize, IReadOnlyList<PlacedLine> Lines)
{
    /// <summary>Margen horizontal a cada lado, como fracción del ancho (L3).</summary>
    public const double MarginFraction = 0.06;

    /// <summary>Tamaño mínimo al que se encoge una página que no cabe, como fracción del tamaño base (L4).</summary>
    public const double MinShrink = 0.4;

    /// <summary>
    /// Calcula el diseño de una página. Las medidas del estilo valen para un cuadro de 1080 de alto (L1); las filas
    /// miden tamaño × interlineado y el bloque se centra en vertical (L2) salvo que el estilo lo pegue arriba o abajo;
    /// el margen es el 6 % del ancho (L3); si la frase más ancha no cabe, toda la página se encoge sin bajar del 40 %
    /// (L4); la primera palabra se coloca según la alineación y las demás van una tras otra separadas por un espacio
    /// de la fuente multiplicado por el espaciado entre palabras del estilo (L5).
    /// </summary>
    /// <param name="measure">Ancho de un texto con un tamaño de fuente: <c>(texto, tamaño) → ancho</c>.</param>
    public static FrameLayout Compute(
        LyricPage page,
        IReadOnlyList<LyricLine> lines,
        KaraokeStyle style,
        int width,
        int height,
        Func<string, float, float> measure)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(measure);

        var scale = height / 1080.0;
        var baseSize = StyleLimits.ClampFontSize(style.FontSize) * scale;
        var rowHeight = (float)(baseSize * StyleLimits.ClampLineSpacing(style.LineSpacing));
        var rows = StyleLimits.ClampLinesToDisplay(style.LinesToDisplay);
        if (rows * rowHeight > 0.9 * height)
        {
            // El bloque de filas no ocupa más del 90 % del alto: se encogen fila y fuente por igual.
            var factor = 0.9 * height / (rows * rowHeight);
            baseSize *= factor;
            rowHeight = (float)(rowHeight * factor);
        }

        var top = BlockTop(style, height, rows, page.Lines.Count, rowHeight);
        var usable = width * (1 - 2 * MarginFraction);
        var margin = (float)(width * MarginFraction);

        var gapFactor = TextLook.WordGapFactor(style);

        float LineWidth(LyricLine line, float size)
        {
            var total = 0f;
            foreach (var word in line.Words)
                total += measure(TextLook.Display(style, word.Text), size);
            return total + (line.Words.Count - 1) * measure(" ", size) * gapFactor;
        }

        var fontSize = (float)baseSize;
        var widest = 0f;
        foreach (var index in page.Lines)
            widest = Math.Max(widest, LineWidth(lines[index], fontSize));
        if (widest > usable)
            fontSize = (float)Math.Max(baseSize * usable / widest, baseSize * MinShrink);

        var space = measure(" ", fontSize) * gapFactor;
        var placed = new List<PlacedLine>(page.Lines.Count);
        for (var j = 0; j < page.Lines.Count; j++)
        {
            var index = page.Lines[j];
            var line = lines[index];
            var lineWidth = LineWidth(line, fontSize);
            var x = style.Alignment switch
            {
                LyricsAlignment.Left => margin,
                LyricsAlignment.Right => width - margin - lineWidth,
                _ => (width - lineWidth) / 2f,
            };

            var words = new List<PlacedWord>(line.Words.Count);
            for (var w = 0; w < line.Words.Count; w++)
            {
                var text = TextLook.Display(style, line.Words[w].Text);
                var wordWidth = measure(text, fontSize);
                words.Add(new PlacedWord(new WordRef(index, w), text, x, wordWidth));
                x += wordWidth + space;
            }

            placed.Add(new PlacedLine(index, 0f, top + j * rowHeight, rowHeight, words));
        }

        return new FrameLayout(fontSize, placed);
    }

    // Arriba el bloque se ancla por su borde superior y abajo por el inferior, con las filas que tiene la página: así
    // la última frase queda siempre a la misma distancia del borde. Nunca sale del cuadro.
    private static float BlockTop(KaraokeStyle style, int height, int rows, int pageLines, float rowHeight)
    {
        var margin = (float)(height * StyleLimits.ClampVerticalMargin(style.VerticalMargin) / 100.0);
        var top = style.VerticalPosition switch
        {
            VerticalPosition.Top => margin,
            VerticalPosition.Bottom => height - margin - pageLines * rowHeight,
            _ => (height - rows * rowHeight) / 2f,
        };

        var block = (style.VerticalPosition == VerticalPosition.Bottom ? pageLines : rows) * rowHeight;
        return Math.Clamp(top, 0f, Math.Max(0f, height - block));
    }
}
