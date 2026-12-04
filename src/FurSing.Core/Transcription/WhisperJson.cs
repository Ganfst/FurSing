using System.Text;
using System.Text.Json;

namespace FurSing.Core.Transcription;

/// <summary>Lee el JSON completo (<c>-ojf</c>) de whisper.cpp y lo convierte en palabras con tiempos.</summary>
public static class WhisperJson
{
    private const int MinWordMs = 50;
    private const int MaxDtwCentiseconds = int.MaxValue / 10;

    /// <summary>
    /// Nunca lanza: un archivo ilegible o inesperado da un resultado sin tramos y quien llama avisa de que no hubo resultado.
    /// Los tiempos son los del reconocedor y se tratan como un borrador: ninguna regla supone que sean correctos.
    /// </summary>
    public static TranscriptionResult Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return TranscriptionResult.Empty;

        try
        {
            using var document = JsonDocument.Parse(json.TrimStart('﻿'), new JsonDocumentOptions { AllowTrailingCommas = true });
            return Read(document.RootElement);
        }
        catch (JsonException)
        {
            return TranscriptionResult.Empty;
        }
    }

    private static TranscriptionResult Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return TranscriptionResult.Empty;

        var language = string.Empty;
        if (root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
            && result.TryGetProperty("language", out var code) && code.ValueKind == JsonValueKind.String)
            language = code.GetString() ?? string.Empty;

        if (!root.TryGetProperty("transcription", out var transcription) || transcription.ValueKind != JsonValueKind.Array)
            return new TranscriptionResult(language, []);

        var segments = new List<List<RawToken>>();
        foreach (var segment in transcription.EnumerateArray())
        {
            var tokens = new List<RawToken>();
            if (segment.ValueKind == JsonValueKind.Object && segment.TryGetProperty("tokens", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var token in list.EnumerateArray())
                {
                    if (ReadToken(token) is { } raw)
                        tokens.Add(raw);
                }
            }

            segments.Add(tokens);
        }

        var hasDtw = segments.Any(tokens => tokens.Any(token => token.Dtw >= 0));
        var words = new List<Word>();
        var lastEnd = (int?)null;
        for (var s = 0; s < segments.Count; s++)
            BuildWords(segments[s], s, hasDtw, words, ref lastEnd);

        MakeConsistent(words);

        var segmentList = new List<TranscribedSegment>();
        for (var i = 0; i < words.Count;)
        {
            var j = i;
            while (j < words.Count && words[j].Segment == words[i].Segment)
                j++;

            var group = words.GetRange(i, j - i).Select(w => new TranscribedWord(w.Text.ToString(), w.Start, w.End, w.Confidence)).ToList();
            segmentList.Add(new TranscribedSegment(group[0].StartMs, group[^1].EndMs, group));
            i = j;
        }

        return new TranscriptionResult(language, segmentList);
    }

    private static RawToken? ReadToken(JsonElement token)
    {
        if (token.ValueKind != JsonValueKind.Object || !token.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String)
            return null;

        var value = text.GetString() ?? string.Empty;

        // Los especiales (inicio, marcas de tiempo, etiquetas de idioma) no son texto cantado.
        if (value.StartsWith("[_", StringComparison.Ordinal) || (value.Contains("<|", StringComparison.Ordinal) && value.Contains("|>", StringComparison.Ordinal)))
            return null;

        var from = 0;
        var to = 0;
        if (token.TryGetProperty("offsets", out var offsets) && offsets.ValueKind == JsonValueKind.Object)
        {
            from = ReadInt(offsets, "from", 0);
            to = ReadInt(offsets, "to", 0);
        }

        var dtw = Math.Min(ReadInt(token, "t_dtw", -1), MaxDtwCentiseconds);
        var p = token.TryGetProperty("p", out var probability) && probability.ValueKind == JsonValueKind.Number && probability.TryGetDouble(out var number)
            ? number
            : 0;

        return new RawToken(value, Math.Max(0, from), Math.Max(0, to), dtw, p);
    }

    private static int ReadInt(JsonElement parent, string name, int fallback)
        => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : fallback;

    private static void BuildWords(List<RawToken> tokens, int segment, bool hasDtw, List<Word> words, ref int? lastEnd)
    {
        var first = words.Count;
        Word? current = null;
        var pendingSpace = false;
        var opening = new StringBuilder();

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            var text = token.Text.Trim();
            if (text.Length == 0)
            {
                pendingSpace = true;
                continue;
            }

            var leadingSpace = pendingSpace || char.IsWhiteSpace(token.Text[0]);
            pendingSpace = false;
            var end = token.Dtw >= 0 ? token.Dtw * 10 : token.To;

            if (!HasLetterOrDigit(text))
            {
                // Lo que abre (¿ ¡ ( « ") va pegado a lo que sigue, no a lo anterior: se reconoce porque el espacio lo lleva por delante
                // y la palabra siguiente no lo lleva.
                if (opening.Length > 0 || ((leadingSpace || current is null) && NextGluesToThis(tokens, index)))
                {
                    opening.Append(text);
                    continue;
                }

                // La puntuación nunca abre una palabra: sin palabra previa en el tramo se descarta.
                if (current is null)
                    continue;

                current.Text.Append(text);
                current.End = end;
                current.OffsetTo = token.To;
                current.Confidence = Math.Min(current.Confidence, token.P);
                lastEnd = end;
                continue;
            }

            if (leadingSpace || current is null || opening.Length > 0)
            {
                current = new Word(segment, lastEnd, token.From, token.P);
                words.Add(current);
                current.Text.Append(opening);
                opening.Clear();
            }
            else
            {
                current.Confidence = Math.Min(current.Confidence, token.P);
            }

            current.Text.Append(text);
            current.End = end;
            current.OffsetTo = token.To;
            lastEnd = end;
        }

        for (var i = first; i < words.Count; i++)
        {
            var word = words[i];
            if (hasDtw)
            {
                // Un tramo instrumental antes de una palabra no debe encenderla todo el rato: se limita a lo que dura cantarla.
                var longest = Math.Clamp(250 + 90 * Letters(word.Text), 300, 1500);
                word.Start = Math.Max(Math.Max(0, word.PreviousEnd ?? 0), word.End - longest);
            }
            else
            {
                word.Start = word.OffsetFrom;
                word.End = word.OffsetTo;
            }
        }
    }

    private static bool NextGluesToThis(List<RawToken> tokens, int index)
    {
        var next = index + 1;
        return next < tokens.Count && tokens[next].Text.Trim().Length > 0 && !char.IsWhiteSpace(tokens[next].Text[0]);
    }

    // Los inicios no bajan; cuando dos palabras empiezan a menos de 50 ms se adelanta la anterior y se recorta su fin, sin mover
    // la posterior.
    private static void MakeConsistent(List<Word> words)
    {
        for (var i = 1; i < words.Count; i++)
            words[i].Start = Math.Max(words[i].Start, words[i - 1].Start);

        for (var i = words.Count - 2; i >= 0; i--)
            words[i].Start = Math.Max(0, Math.Min(words[i].Start, words[i + 1].Start - MinWordMs));

        // Solo se llega aquí con palabras pegadas al origen: no se puede adelantar más a la anterior.
        for (var i = 1; i < words.Count; i++)
            words[i].Start = Math.Max(words[i].Start, words[i - 1].Start + MinWordMs);

        for (var i = 0; i < words.Count; i++)
        {
            var end = Math.Max(words[i].End, words[i].Start + MinWordMs);
            words[i].End = i + 1 < words.Count ? Math.Min(end, words[i + 1].Start) : end;
        }
    }

    private static bool HasLetterOrDigit(string text) => Letters(text) > 0;

    private static int Letters(string text) => text.EnumerateRunes().Count(Rune.IsLetterOrDigit);

    private static int Letters(StringBuilder text) => Letters(text.ToString());

    private readonly record struct RawToken(string Text, int From, int To, int Dtw, double P);

    private sealed class Word(int segment, int? previousEnd, int offsetFrom, double confidence)
    {
        public int Segment { get; } = segment;

        public int? PreviousEnd { get; } = previousEnd;

        public int OffsetFrom { get; } = offsetFrom;

        public int OffsetTo { get; set; }

        public StringBuilder Text { get; } = new();

        public int Start { get; set; }

        public int End { get; set; }

        public double Confidence { get; set; } = confidence;
    }
}
