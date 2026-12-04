using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Convierte lo leído de un archivo de subtítulos en frases del proyecto.</summary>
public static class SubtitleConverter
{
    /// <summary>
    /// Cada palabra con tiempos los conserva si caben en el audio; el resultado queda en forma normal
    /// (<see cref="LyricsTiming.Normalize"/>), de modo que el proyecto no necesite reparación al abrirse.
    /// </summary>
    /// <param name="audioDurationMs">Duración del audio; <c>null</c> si no se conoce.</param>
    /// <param name="phraseEndCapMs">Tope de la duración de la última palabra de una frase.</param>
    public static List<LyricLine> ToLyricLines(SubtitleImport import, int? audioDurationMs, int phraseEndCapMs)
    {
        ArgumentNullException.ThrowIfNull(import);

        var cap = Math.Clamp(phraseEndCapMs, TimingRules.MinPhraseEndCapMs, TimingRules.MaxPhraseEndCapMs);
        var result = new List<LyricLine>();

        for (var i = 0; i < import.Lines.Count; i++)
        {
            var line = import.Lines[i];
            if (line.Words.Count == 0)
                continue;

            var words = Resolve(line, NextStart(import.Lines, i), cap, audioDurationMs)
                .Select(w => new LyricWord { Text = w.Text, StartMs = w.StartMs, EndMs = w.EndMs })
                .ToList();

            result.Add(new LyricLine { StartsStanza = line.StartsStanza, Words = words });
        }

        LyricsTiming.Normalize(result, cap);

        // Normalize pone el fin de las palabras que no lo traían: solo después se puede recortar al audio.
        if (audioDurationMs is > 0)
        {
            LimitToAudio(result, audioDurationMs.Value);
            LyricsTiming.Normalize(result, cap);
        }

        return result;
    }

    private static int? NextStart(IReadOnlyList<ImportedLine> lines, int index)
    {
        for (var i = index + 1; i < lines.Count; i++)
        {
            if (lines[i].Words.Count > 0 && lines[i].StartMs is { } start)
                return start;
        }

        return null;
    }

    private static IReadOnlyList<ImportedWord> Resolve(ImportedLine line, int? nextStart, int cap, int? audioDurationMs)
    {
        // Con tiempos propios (karaoke) se respetan; los fines que falten los deriva Normalize.
        if (line.StartMs is not { } start || line.Words.Any(w => w.StartMs is not null))
            return line.Words;

        // Una frase sin fin acaba donde empieza la siguiente; la última, en el tope de fin de frase.
        var lastEnd = (int)Math.Min((long)start + cap, audioDurationMs is > 0 ? audioDurationMs.Value : int.MaxValue);
        var end = line.EndMs ?? (nextStart is { } next && next > start ? next : lastEnd);
        if (end <= start)
            return line.Words;

        var times = WordTimeSharing.Share(line.Words.Select(w => w.Text).ToList(), start, end);
        return line.Words.Select((w, i) => new ImportedWord(w.Text, times[i].Start, times[i].End)).ToList();
    }

    // Una palabra que empieza después del audio pierde sus tiempos; la que lo cruza se recorta al final del audio.
    private static void LimitToAudio(List<LyricLine> lines, int durationMs)
    {
        foreach (var word in lines.SelectMany(l => l.Words))
        {
            if (word.StartMs is not { } start)
                continue;

            var end = Math.Min(word.EndMs ?? int.MaxValue, durationMs);
            if (start >= durationMs || end < start + TimingRules.MinWordMs)
            {
                word.StartMs = null;
                word.EndMs = null;
            }
            else if (word.EndMs is not null)
            {
                word.EndMs = end;
            }
        }
    }
}
