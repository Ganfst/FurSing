using System.Text;
using System.Text.RegularExpressions;
using FurSing.Core.Lyrics.Subtitles;

namespace FurSing.Core.Transcription;

/// <summary>Convierte lo reconocido en frases de letra, con los tiempos de las palabras tal como llegaron.</summary>
public static class TranscriptLines
{
    private const int SilenceBreakMs = 700;
    private const int MaxLineCharacters = 42;
    private const int MaxLineWords = 8;
    private const string SentenceEnders = ".!?…。！？．｡‼⁇⁈⁉";
    private const string Commas = ",，、";
    private const string Closers = "\"'”’»)]}」』）】";

    private static readonly Regex Remarks = new(@"\[[^\]]*\]|\([^)]*\)|\{[^}]*\}|\*[^*]*\*|（[^）]*）|【[^】]*】", RegexOptions.CultureInvariant);

    public static SubtitleImport Build(TranscriptionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var lines = new List<ImportedLine>();
        foreach (var segment in result.Segments)
        {
            if (segment.Words.Count == 0 || IsRemark(segment))
                continue;

            AddSegment(lines, Pieces(segment));
        }

        return new SubtitleImport(SubtitleFormat.Transcription, lines, null, null, null, 0);
    }

    private static void AddSegment(List<ImportedLine> lines, List<Piece> pieces)
    {
        var line = new List<Piece>();
        foreach (var piece in pieces)
        {
            if (line.Count > 0)
            {
                var previous = line[^1];
                if (piece.StartMs - previous.EndMs >= SilenceBreakMs || previous.EndsSentence)
                {
                    Emit(lines, line);
                    line = [];
                }
                else if (line.Count + 1 > MaxLineWords || Length(line) + 1 + piece.Text.Length > MaxLineCharacters)
                {
                    // Cortar tras la última coma deja frases más naturales, siempre que quede una pareja de palabras a cada lado.
                    var cut = LatestComma(line);
                    if (cut < 0)
                    {
                        Emit(lines, line);
                        line = [];
                    }
                    else
                    {
                        Emit(lines, line.GetRange(0, cut + 1));
                        line = line.GetRange(cut + 1, line.Count - cut - 1);
                    }
                }
            }

            line.Add(piece);
        }

        Emit(lines, line);
    }

    private static int LatestComma(List<Piece> line)
    {
        for (var i = line.Count - 1; i >= 1; i--)
        {
            // A la izquierda quedan i + 1 palabras (al menos dos por el índice); a la derecha, lo que sigue a la coma más la que entra.
            if (EndsWithAny(line[i].Text, Commas) && line.Count - i >= 2)
                return i;
        }

        return -1;
    }

    private static void Emit(List<ImportedLine> lines, List<Piece> line)
    {
        if (line.Count == 0)
            return;

        var start = line[0].StartMs;
        var stanza = lines.Count == 0 || (lines[^1].EndMs is { } previousEnd && start - previousEnd >= SubtitleReader.StanzaGapMs);
        var words = line.Select(p => new ImportedWord(p.Text, p.StartMs, p.EndMs)).ToList();
        lines.Add(new ImportedLine(words, start, line[^1].EndMs, stanza));
    }

    private static int Length(List<Piece> line) => line.Sum(p => p.Text.Length) + line.Count - 1;

    private static List<Piece> Pieces(TranscribedSegment segment)
    {
        // Sin espacios no hay palabras que separar: el texto entero llega como una sola y se parte por la puntuación.
        if (segment.Words.Count == 1 && ContainsUnspacedScript(segment.Words[0].Text))
            return SplitUnspaced(segment.Words[0]);

        return segment.Words.Select(w => new Piece(w.Text, w.StartMs, w.EndMs, EndsSentence(w.Text))).ToList();
    }

    private static List<Piece> SplitUnspaced(TranscribedWord word)
    {
        var texts = new List<string>();
        var endsSentence = new List<bool>();
        var current = new StringBuilder();
        foreach (var rune in word.Text.EnumerateRunes())
        {
            if (Rune.IsPunctuation(rune) || Rune.IsSymbol(rune) || Rune.IsWhiteSpace(rune))
            {
                if (current.Length > 0)
                {
                    texts.Add(current.ToString());
                    endsSentence.Add(false);
                    current.Clear();
                }

                if (texts.Count > 0 && SentenceEnders.Contains(rune.ToString(), StringComparison.Ordinal))
                    endsSentence[^1] = true;
            }
            else
            {
                current.Append(rune.ToString());
            }
        }

        if (current.Length > 0)
        {
            texts.Add(current.ToString());
            endsSentence.Add(false);
        }

        if (texts.Count == 0)
            return [];

        var times = WordTimeSharing.Share(texts, word.StartMs, word.EndMs);
        return texts.Select((text, i) => new Piece(text, times[i].Start, times[i].End, endsSentence[i])).ToList();
    }

    private static bool ContainsUnspacedScript(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            var v = rune.Value;
            if (v is >= 0x3040 and <= 0x30FF or >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0x0E00 and <= 0x0E7F
                or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x2A6DF)
                return true;
        }

        return false;
    }

    private static bool EndsSentence(string text)
    {
        var trimmed = text.TrimEnd(Closers.ToCharArray());
        return trimmed.Length > 0 && SentenceEnders.Contains(trimmed[^1]);
    }

    private static bool EndsWithAny(string text, string characters) => text.Length > 0 && characters.Contains(text[^1]);

    // El programa a veces «transcribe» lo que oye que no es letra: [Música], (aplausos), *risas*, notas musicales.
    // Los corchetes de apertura de un tramo se descartan al leer la puntuación inicial, así que también se reconoce un cierre suelto.
    private static bool IsRemark(TranscribedSegment segment)
    {
        var text = Remarks.Replace(string.Join(' ', segment.Words.Select(w => w.Text)), " ");
        var stray = text.IndexOfAny([']', ')', '}', '*', '）', '】']);
        if (stray >= 0)
            text = text[(stray + 1)..];

        return !text.EnumerateRunes().Any(Rune.IsLetterOrDigit);
    }

    private readonly record struct Piece(string Text, int StartMs, int EndMs, bool EndsSentence);
}
