using System.Globalization;
using System.Text;
using System.Text.Json;
using FurSing.Core.Transcription;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Salida real recortada del programa, JSON sintético y comparación con los tiempos verdaderos de las muestras.</summary>
internal static class TranscriptionTestKit
{
    public sealed record TruthWord(string Text, int StartMs);

    /// <summary>Lo que escribió whisper.cpp con el recorte de campos que usa Parse (<c>Data\NOMBRE.json</c>).</summary>
    public static string Real(string name)
    {
        using var stream = typeof(TranscriptionTestKit).Assembly.GetManifestResourceStream($"Transcription.Data.{name}.json")
            ?? throw new InvalidOperationException($"Falta el recurso {name}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static TruthWord[] Truth(string name)
    {
        using var document = JsonDocument.Parse(Real(name + ".palabras"));
        return document.RootElement.EnumerateArray()
            .Select(e => new TruthWord(e.GetProperty("text").GetString()!, e.GetProperty("startMs").GetInt32()))
            .ToArray();
    }

    public static (string Text, int From, int To, int Dtw, double P) Tok(string text, int from, int to, int dtw = -1, double p = 0.9)
        => (text, from, to, dtw, p);

    /// <summary>Un tramo con la forma que escribe <c>-ojf</c>; el primer token es el inicio especial, como en los archivos reales.</summary>
    public static object Seg(params (string Text, int From, int To, int Dtw, double P)[] tokens)
    {
        var all = new List<object>
        {
            new { text = "[_BEG_]", offsets = new { from = 0, to = 0 }, p = 0.9, t_dtw = -1 },
        };
        all.AddRange(tokens.Select(t => (object)new { text = t.Text, offsets = new { from = t.From, to = t.To }, p = t.P, t_dtw = t.Dtw }));
        return new { offsets = new { from = 0, to = 0 }, text = string.Concat(tokens.Select(t => t.Text)), tokens = all };
    }

    public static string Doc(string language, params object[] segments)
        => JsonSerializer.Serialize(new { result = new { language }, transcription = segments });

    public static TranscriptionResult Parse(params object[] segments) => WhisperJson.Parse(Doc("es", segments));

    public static TranscribedWord[] Words(TranscriptionResult result) => result.Segments.SelectMany(s => s.Words).ToArray();

    /// <summary>Los inicios no bajan, ninguna palabra acaba antes de empezar, dura 50 ms o más y no pisa a la siguiente.</summary>
    public static void AssertConsistent(TranscriptionResult result)
    {
        var words = Words(result);
        for (var i = 0; i < words.Length; i++)
        {
            Assert.True(words[i].EndMs - words[i].StartMs >= 50, $"«{words[i].Text}» dura menos de 50 ms");
            if (i + 1 < words.Length)
            {
                Assert.True(words[i + 1].StartMs >= words[i].StartMs, $"El inicio de «{words[i + 1].Text}» baja");
                Assert.True(words[i].EndMs <= words[i + 1].StartMs, $"«{words[i].Text}» pisa a «{words[i + 1].Text}»");
            }
        }

        foreach (var segment in result.Segments)
        {
            Assert.NotEmpty(segment.Words);
            Assert.Equal(segment.Words[0].StartMs, segment.StartMs);
            Assert.Equal(segment.Words[^1].EndMs, segment.EndMs);
        }
    }

    /// <summary>
    /// Empareja las palabras reconocidas con las verdaderas (subsecuencia común más larga sobre el texto sin acentos ni
    /// puntuación) y devuelve el error de cada inicio emparejado: reconocido menos verdadero.
    /// </summary>
    public static List<int> StartErrors(TranscriptionResult result, TruthWord[] truth)
    {
        var heard = Words(result);
        var a = heard.Select(w => Normalize(w.Text)).ToArray();
        var b = truth.Select(w => Normalize(w.Text)).ToArray();
        var table = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
                table[i, j] = a[i] == b[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
        }

        var errors = new List<int>();
        for (int i = 0, j = 0; i < a.Length && j < b.Length;)
        {
            if (a[i] == b[j])
            {
                errors.Add(heard[i].StartMs - truth[j].StartMs);
                i++;
                j++;
            }
            else if (table[i + 1, j] >= table[i, j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return errors;
    }

    public static double MedianAbsolute(IEnumerable<int> errors)
    {
        var sorted = errors.Select(Math.Abs).Order().ToArray();
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;
    }

    private static string Normalize(string text)
    {
        var builder = new StringBuilder();
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(ch) && CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }
}
