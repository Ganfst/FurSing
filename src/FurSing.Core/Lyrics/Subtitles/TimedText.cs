using System.Text;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>
/// Texto de una entrada ya sin etiquetas de formato, con las marcas de tiempo que había dentro
/// (posición en el texto y tiempo absoluto). De él salen las palabras con sus tiempos.
/// </summary>
internal sealed class TimedText
{
    private const int MinWordMs = 50;

    private readonly StringBuilder _text = new();

    private readonly List<(int Index, int Ms)> _marks = [];

    public void Append(char c) => _text.Append(c);

    public void Append(string text) => _text.Append(text);

    public void LineBreak() => _text.Append('\n');

    /// <summary>La palabra que empiece en este punto del texto empieza en <paramref name="ms"/>.</summary>
    public void Mark(long ms) => _marks.Add((_text.Length, (int)Math.Clamp(ms, 0, int.MaxValue)));

    /// <summary>
    /// Separa el texto en frases (una por salto de línea) y palabras con el mismo criterio que el lector de letras.
    /// Si ninguna palabra trae tiempo y se conoce el intervalo de la entrada, se reparte entre todas.
    /// </summary>
    /// <param name="implicitStartMs">Inicio de lo que va antes de la primera marca, si ese texto existe; <c>null</c> lo deja sin tiempo.</param>
    public List<List<ImportedWord>> Build(int? cueStart, int? cueEnd, int? implicitStartMs)
    {
        // Mismos cortes de línea que LyricsParser; cada uno ocupa un carácter, así que las marcas siguen en su sitio.
        var text = _text.ToString().ReplaceLineEndings("\n");
        var marks = new List<(int Index, int Ms)>(_marks);
        if (implicitStartMs is { } first && marks.Count > 0 && !IsBlank(text.AsSpan(0, marks[0].Index)))
            marks.Insert(0, (0, first));

        var texts = new List<List<string>>();
        var starts = new List<List<int?>>();
        var offset = 0;
        var mark = 0;
        foreach (var segment in text.Split('\n'))
        {
            var words = LyricsParser.Parse(segment) is [{ } line, ..] ? line.Words : [];
            if (words.Count > 0)
            {
                var tokenStarts = TokenStarts(segment, offset);
                var lineTexts = new List<string>();
                var lineStarts = new List<int?>();
                var token = 0;
                foreach (var word in words)
                {
                    // Una palabra unida a signos sueltos ocupa varios tokens: manda el primero con tiempo.
                    var tokens = word.Text.Count(c => c == ' ') + 1;
                    int? start = null;
                    for (var i = 0; i < tokens && token + i < tokenStarts.Count; i++)
                    {
                        start = StartAt(text, marks, ref mark, tokenStarts[token + i]);
                        if (start is not null)
                            break;
                    }

                    token += tokens;
                    lineTexts.Add(word.Text);
                    lineStarts.Add(start);
                }

                texts.Add(lineTexts);
                starts.Add(lineStarts);
            }

            offset += segment.Length + 1;
        }

        return Assemble(texts, starts, cueStart, cueEnd);
    }

    private static List<List<ImportedWord>> Assemble(List<List<string>> texts, List<List<int?>> starts, int? cueStart, int? cueEnd)
    {
        var result = new List<List<ImportedWord>>();
        var timed = starts.SelectMany(s => s).Where(s => s is not null).Select(s => s!.Value).ToList();

        if (timed.Count == 0)
        {
            var shared = cueStart is { } s && cueEnd is { } e
                ? WordTimeSharing.Share(texts.SelectMany(t => t).ToList(), s, e)
                : null;

            var next = 0;
            foreach (var line in texts)
            {
                var words = new List<ImportedWord>();
                foreach (var word in line)
                {
                    words.Add(shared is null ? new ImportedWord(word, null, null) : new ImportedWord(word, shared[next].Start, shared[next].End));
                    next++;
                }

                result.Add(words);
            }

            return result;
        }

        var seen = 0;
        for (var l = 0; l < texts.Count; l++)
        {
            var words = new List<ImportedWord>();
            for (var w = 0; w < texts[l].Count; w++)
            {
                if (starts[l][w] is not { } start)
                {
                    words.Add(new ImportedWord(texts[l][w], null, null));
                    continue;
                }

                seen++;
                int? end = seen < timed.Count ? timed[seen] : cueEnd;
                words.Add(new ImportedWord(texts[l][w], start, end is { } e && e >= start + MinWordMs ? e : null));
            }

            result.Add(words);
        }

        return result;
    }

    private static List<int> TokenStarts(string segment, int offset)
    {
        var starts = new List<int>();
        var inToken = false;
        for (var i = 0; i < segment.Length; i++)
        {
            var space = char.IsWhiteSpace(segment[i]);
            if (!space && !inToken)
                starts.Add(offset + i);

            inToken = !space;
        }

        return starts;
    }

    // Una marca vale para el texto que la sigue; los espacios entre la marca y la palabra no la anulan,
    // pero otra letra sí: entonces la palabra empieza a mitad de una sílaba y no tiene inicio propio.
    private static int? StartAt(string text, List<(int Index, int Ms)> marks, ref int mark, int position)
    {
        while (mark + 1 < marks.Count && marks[mark + 1].Index <= position)
            mark++;

        if (marks.Count == 0 || marks[mark].Index > position)
            return null;

        return IsBlank(text.AsSpan(marks[mark].Index, position - marks[mark].Index)) ? marks[mark].Ms : null;
    }

    private static bool IsBlank(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c))
                return false;
        }

        return true;
    }
}
