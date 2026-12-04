using FurSing.Core.Timing;

namespace FurSing.App.Timeline;

/// <summary>Lo que hay bajo el ratón en la línea de tiempo, según <see cref="TimelineHitTest.At"/>.</summary>
/// <param name="Kind">Qué clase de elemento es.</param>
/// <param name="Word">La palabra, cuando es una palabra o uno de sus bordes.</param>
/// <param name="Line">La frase de esa palabra, o la frase cuya franja se toca; -1 si no hay ninguna.</param>
public readonly record struct TimelineHit(TimelineHitKind Kind, WordRef Word = default, int Line = -1)
{
    public static TimelineHit Seek => new(TimelineHitKind.Seek);

    public bool IsWord => Kind is TimelineHitKind.WordBody or TimelineHitKind.WordStart or TimelineHitKind.WordEnd;
}
