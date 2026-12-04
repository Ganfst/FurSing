using FurSing.Core.Model;

namespace FurSing.Rendering;

/// <summary>Reparte la letra en páginas y decide cuál se ve en cada instante. No usa tipos de SkiaSharp.</summary>
public static class LyricPager
{
    /// <summary>Una página aparece este tiempo antes de su primera palabra.</summary>
    public const int LeadInMs = 2000;

    /// <summary>Una página se queda este tiempo después de su última palabra.</summary>
    public const int LingerMs = 600;

    /// <summary>
    /// Construye las páginas en orden de documento. <paramref name="linesPerPage"/> se lleva a los límites del estilo (P1);
    /// las frases sin palabras se saltan (P2); una frase que empieza estrofa abre página (P3); una página sin
    /// ninguna palabra sincronizada no se devuelve (P4).
    /// </summary>
    public static IReadOnlyList<LyricPage> BuildPages(IReadOnlyList<LyricLine> lines, int linesPerPage)
    {
        ArgumentNullException.ThrowIfNull(lines);
        linesPerPage = StyleLimits.ClampLinesToDisplay(linesPerPage);

        var groups = new List<List<int>>();
        List<int>? current = null;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Words.Count == 0)
                continue;

            if (current is null || current.Count >= linesPerPage || lines[i].StartsStanza)
            {
                current = [];
                groups.Add(current);
            }

            current.Add(i);
        }

        var timed = new List<(List<int> Lines, int Start, int End)>();
        foreach (var group in groups)
        {
            int? start = null;
            int? end = null;
            foreach (var index in group)
            {
                foreach (var word in lines[index].Words)
                {
                    if (word.StartMs is not { } s || word.EndMs is not { } e)
                        continue;

                    start = start is { } a ? Math.Min(a, s) : s;
                    end = end is { } b ? Math.Max(b, e) : e;
                }
            }

            if (start is { } first && end is { } last)
                timed.Add((group, first, last));
        }

        var showTimes = new int[timed.Count];
        for (var i = 0; i < timed.Count; i++)
        {
            var show = Math.Max(0, timed[i].Start - LeadInMs);
            if (i > 0)
                show = Math.Max(show, timed[i - 1].End);
            showTimes[i] = show;
        }

        var pages = new List<LyricPage>(timed.Count);
        for (var i = 0; i < timed.Count; i++)
        {
            var hide = timed[i].End + LingerMs;
            if (i + 1 < timed.Count)
                hide = Math.Min(hide, showTimes[i + 1]);
            var show = Math.Min(showTimes[i], hide);

            var group = timed[i].Lines;
            pages.Add(new LyricPage(group[0], group.Count, timed[i].Start, timed[i].End, show, hide)
            {
                Lines = group.ToArray(),
            });
        }

        return pages;
    }

    /// <summary>La página con <c>ShowMs ≤ timeMs &lt; HideMs</c>, o <c>null</c> si no hay ninguna (P7).</summary>
    public static LyricPage? FindVisible(IReadOnlyList<LyricPage> pages, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(pages);
        foreach (var page in pages)
        {
            if (timeMs >= page.ShowMs && timeMs < page.HideMs)
                return page;
        }

        return null;
    }

    /// <summary>
    /// Fracción de la palabra ya cantada en <paramref name="timeMs"/>: 0 si no está sincronizada o aún no empieza,
    /// 1 cuando termina, y lineal entre medias (P8).
    /// </summary>
    public static double GetProgress(LyricWord word, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (word.StartMs is not { } start || word.EndMs is not { } end || timeMs <= start)
            return 0;
        if (timeMs >= end)
            return 1;

        return (timeMs - start) / (double)(end - start);
    }
}
