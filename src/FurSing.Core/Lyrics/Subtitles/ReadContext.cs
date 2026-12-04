namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Estado de una lectura: cuenta lo descartado y aplica los límites contra archivos desmesurados.</summary>
internal sealed class ReadContext
{
    public const int MaxCues = 20_000;

    public const int MaxLineLength = 2_000;

    private static readonly char[] LineBreaks = ['\r', '\n'];

    private int _cues;

    public int Skipped { get; private set; }

    public void Skip() => Skipped++;

    /// <summary>Reserva una entrada; si ya se alcanzó el límite la cuenta como descartada.</summary>
    public bool TryReserveCue()
    {
        if (_cues >= MaxCues)
        {
            Skipped++;
            return false;
        }

        _cues++;
        return true;
    }

    public IEnumerable<string> Lines(string text) => EnumerateLines(text, this);

    /// <summary>Separa líneas sin crear una lista y recorta las que superan el límite (cuenta cada una si hay contexto).</summary>
    public static IEnumerable<string> EnumerateLines(string text, ReadContext? context)
    {
        var start = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
        while (true)
        {
            var stop = text.IndexOfAny(LineBreaks, start);
            var end = stop < 0 ? text.Length : stop;
            var length = end - start;
            if (length > MaxLineLength)
            {
                length = MaxLineLength;
                context?.Skip();
            }

            yield return text.Substring(start, length);
            if (stop < 0)
                yield break;

            start = stop + 1;
            if (text[stop] == '\r' && start < text.Length && text[start] == '\n')
                start++;
        }
    }
}
