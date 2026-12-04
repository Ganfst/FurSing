using System.Text;
using FurSing.Core.Lyrics.Subtitles;

namespace FurSing.Core.Tests.Lyrics.Subtitles;

/// <summary>Muestras y comprobaciones compartidas por las pruebas de subtítulos. Todos los textos son originales.</summary>
internal static class SubtitleTestKit
{
    public static string Srt(params (int StartMs, int EndMs, string Text)[] cues)
    {
        var text = new StringBuilder();
        for (var i = 0; i < cues.Length; i++)
        {
            text.Append(i + 1).Append('\n')
                .Append(Stamp(cues[i].StartMs)).Append(" --> ").Append(Stamp(cues[i].EndMs)).Append('\n')
                .Append(cues[i].Text).Append("\n\n");
        }

        return text.ToString();
    }

    public static string Stamp(int ms)
        => $"{ms / 3_600_000:00}:{ms / 60_000 % 60:00}:{ms / 1000 % 60:00},{ms % 1000:000}";

    /// <summary>Palabras de una frase con sus tiempos: <c>texto@inicio-fin</c>, con <c>-</c> si no los tiene.</summary>
    public static string Dump(ImportedLine line)
        => string.Join(' ', line.Words.Select(w => w.StartMs is null ? $"{w.Text}@-" : $"{w.Text}@{w.StartMs}-{w.EndMs?.ToString() ?? "?"}"));

    public static string[] Dump(SubtitleImport import) => import.Lines.Select(Dump).ToArray();
}
