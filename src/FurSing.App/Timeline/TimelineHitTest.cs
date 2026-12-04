using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.Timeline;

/// <summary>Decide qué se toca en un punto de la línea de tiempo. Es una función pura.</summary>
public static class TimelineHitTest
{
    // Ancho de la zona de cada borde, y cuánto se puede fallar por fuera de una barra.
    private const double EdgePixels = 6;
    private const double OutsidePixels = 3;

    /// <param name="separateEdges">
    /// Con <c>false</c>, el borde que comparten dos palabras seguidas de una frase es uno solo y se
    /// mueve como el inicio de la de la derecha. Con <c>true</c> (Ctrl pulsado), el lado izquierdo de
    /// ese borde es el fin de la palabra de la izquierda, para poder abrir una pausa entre ambas.
    /// </param>
    public static TimelineHit At(
        IReadOnlyList<LyricLine> lines,
        TimelineViewport viewport,
        TimelineLayout layout,
        double x,
        double y,
        bool separateEdges = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(viewport);

        if (layout.IsInWordLane(y))
            return WordAt(lines, viewport, x, separateEdges) ?? TimelineHit.Seek;

        if (layout.IsInLineStrip(y))
            return LineAt(lines, viewport, x) ?? TimelineHit.Seek;

        return TimelineHit.Seek;
    }

    /// <summary>Tramo que ocupan las palabras sincronizadas de una frase; <c>null</c> si no tiene ninguna.</summary>
    public static (int StartMs, int EndMs)? GetLineSpan(LyricLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        int? start = null, end = null;
        foreach (var word in line.Words)
        {
            if (word.StartMs is not { } wordStart || word.EndMs is not { } wordEnd)
                continue;

            start ??= wordStart;
            end = wordEnd;
        }

        return start is { } s && end is { } e ? (s, e) : null;
    }

    private static TimelineHit? WordAt(IReadOnlyList<LyricLine> lines, TimelineViewport viewport, double x, bool separateEdges)
    {
        TimelineHit? near = null;

        for (var l = 0; l < lines.Count; l++)
        {
            var words = lines[l].Words;
            for (var w = 0; w < words.Count; w++)
            {
                if (words[w].StartMs is not { } start || words[w].EndMs is not { } end)
                    continue;

                double left = viewport.TimeToX(start), right = viewport.TimeToX(end);
                var word = new WordRef(l, w);

                if (x >= left && x < right)
                {
                    // En una barra estrecha los bordes no pueden comerse el cuerpo entero.
                    var edge = Math.Min(EdgePixels, (right - left) / 3);
                    if (x - left <= edge)
                        return new TimelineHit(TimelineHitKind.WordStart, word, l);

                    if (right - x <= edge)
                        return EndOrSharedBoundary(lines, word, separateEdges);

                    return new TimelineHit(TimelineHitKind.WordBody, word, l);
                }

                // Un poco por fuera de la barra se sigue cogiendo su borde, si no hay otra barra debajo.
                if (x < left && left - x <= OutsidePixels)
                    near ??= new TimelineHit(TimelineHitKind.WordStart, word, l);
                else if (x >= right && x - right <= OutsidePixels)
                    near ??= new TimelineHit(TimelineHitKind.WordEnd, word, l);
            }
        }

        return near;
    }

    private static TimelineHit EndOrSharedBoundary(IReadOnlyList<LyricLine> lines, WordRef word, bool separateEdges)
    {
        var words = lines[word.Line].Words;
        var sharesBoundary = word.Word + 1 < words.Count
                             && words[word.Word + 1].StartMs is { } nextStart
                             && nextStart == words[word.Word].EndMs;

        return sharesBoundary && !separateEdges
            ? new TimelineHit(TimelineHitKind.WordStart, new WordRef(word.Line, word.Word + 1), word.Line)
            : new TimelineHit(TimelineHitKind.WordEnd, word, word.Line);
    }

    private static TimelineHit? LineAt(IReadOnlyList<LyricLine> lines, TimelineViewport viewport, double x)
    {
        for (var l = 0; l < lines.Count; l++)
        {
            if (GetLineSpan(lines[l]) is not { } span)
                continue;

            if (x >= viewport.TimeToX(span.StartMs) && x < viewport.TimeToX(span.EndMs))
                return new TimelineHit(TimelineHitKind.Line, default, l);
        }

        return null;
    }
}
