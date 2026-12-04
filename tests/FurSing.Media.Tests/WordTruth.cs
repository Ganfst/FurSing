using System.Globalization;
using System.Text;
using System.Text.Json;
using FurSing.Core.Transcription;

namespace FurSing.Media.Tests;

/// <summary>Compara las palabras reconocidas con las verdaderas de una muestra (mismo criterio que el medidor de la preparación).</summary>
public static class WordTruth
{
    public sealed record Match(int TruthStartMs, int RecognisedStartMs);

    public static IReadOnlyList<(string Text, int StartMs)> Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        return document.RootElement.EnumerateArray()
            .Select(item => (item.GetProperty("text").GetString()!, item.GetProperty("startMs").GetInt32()))
            .ToList();
    }

    public static string Normalise(string text)
    {
        var builder = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    public static string[] Words(TranscriptionResult result) =>
        result.Segments.SelectMany(segment => segment.Words).Select(word => Normalise(word.Text)).Where(word => word.Length > 0).ToArray();

    /// <summary>Empareja las palabras iguales por subsecuencia común más larga.</summary>
    public static List<Match> Align(IReadOnlyList<(string Text, int StartMs)> truth, TranscriptionResult result)
    {
        var heard = result.Segments.SelectMany(segment => segment.Words).Where(word => Normalise(word.Text).Length > 0).ToArray();
        var truthWords = truth.Select(item => Normalise(item.Text)).ToArray();
        var table = new int[truthWords.Length + 1, heard.Length + 1];
        for (var i = truthWords.Length - 1; i >= 0; i--)
        {
            for (var j = heard.Length - 1; j >= 0; j--)
            {
                table[i, j] = truthWords[i] == Normalise(heard[j].Text)
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        var matches = new List<Match>();
        int a = 0, b = 0;
        while (a < truthWords.Length && b < heard.Length)
        {
            if (truthWords[a] == Normalise(heard[b].Text))
                matches.Add(new Match(truth[a++].StartMs, heard[b++].StartMs));
            else if (table[a + 1, b] >= table[a, b + 1])
                a++;
            else
                b++;
        }

        return matches;
    }

    /// <summary>Palabras que sobran o faltan entre dos listas (el mayor tamaño menos la subsecuencia común).</summary>
    public static int Differences(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        var table = new int[first.Count + 1, second.Count + 1];
        for (var i = first.Count - 1; i >= 0; i--)
        {
            for (var j = second.Count - 1; j >= 0; j--)
                table[i, j] = first[i] == second[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
        }

        return Math.Max(first.Count, second.Count) - table[0, 0];
    }

    public static double MedianAbsoluteError(IReadOnlyList<Match> matches)
    {
        var errors = matches.Select(match => Math.Abs(match.RecognisedStartMs - match.TruthStartMs)).Order().ToArray();
        return errors.Length == 0 ? double.PositiveInfinity : errors[errors.Length / 2];
    }
}
