using FurSing.Core.Model;

namespace FurSing.Core.Tests.Contract;

/// <summary>Comprobador propio de la forma normal N1-N3 de la sección 2 del contrato.</summary>
internal static class NormalForm
{
    /// <summary>Devuelve la descripción de la primera violación o <c>null</c> si la hoja está en forma normal.</summary>
    public static string? Check(IReadOnlyList<LyricLine> lines)
    {
        LyricWord? last = null;
        var index = 0;
        foreach (var word in lines.SelectMany(l => l.Words))
        {
            index++;
            var where = $"palabra #{index} '{word.Text}'";

            if ((word.StartMs is null) != (word.EndMs is null))
                return $"N1: {where} tiene solo uno de Start/End ({ContractKit.Fmt(word.StartMs)}:{ContractKit.Fmt(word.EndMs)})";

            if (word.StartMs is not { } start)
                continue;

            var end = (long)word.EndMs!.Value;
            if (start < 0 || end < (long)start + 50)
                return $"N2: {where} {start}-{end}";

            if (last is not null)
            {
                if (start < (long)last.StartMs!.Value + 50)
                    return $"N3 (inicios): {where} inicia en {start}, la anterior sincronizada en {last.StartMs}";
                if (last.EndMs!.Value > start)
                    return $"N3 (fin): la palabra '{last.Text}' termina en {last.EndMs} y '{word.Text}' inicia en {start}";
            }

            last = word;
        }

        return null;
    }

    public static void AssertHolds(IReadOnlyList<LyricLine> lines)
    {
        var problem = Check(lines);
        Assert.True(problem is null, $"{problem} en: {ContractKit.Render(lines)}");
    }
}
