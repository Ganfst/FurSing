using System.Globalization;

namespace FurSing.Core.Transcription;

/// <summary>Ordena nombres como el Explorador: los números por valor y el resto sin distinguir mayúsculas ni acentos.</summary>
internal sealed class ExplorerNameComparer : IComparer<string>
{
    public static ExplorerNameComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        x ??= string.Empty;
        y ??= string.Empty;
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            int result;
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                var (a, nextI) = Run(x, i, digits: true);
                var (b, nextJ) = Run(y, j, digits: true);

                // Sin ceros a la izquierda; «007» y «7» empatan aquí y el desempate final es ordinal.
                a = a.TrimStart('0');
                b = b.TrimStart('0');
                result = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
                i = nextI;
                j = nextJ;
            }
            else
            {
                var (a, nextI) = Run(x, i, digits: false);
                var (b, nextJ) = Run(y, j, digits: false);
                result = string.Compare(a, b, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
                i = nextI;
                j = nextJ;
            }

            if (result != 0)
                return result;
        }

        var rest = (x.Length - i).CompareTo(y.Length - j);
        return rest != 0 ? rest : string.CompareOrdinal(x, y);
    }

    private static (string Text, int Next) Run(string text, int start, bool digits)
    {
        var end = start;
        while (end < text.Length && char.IsAsciiDigit(text[end]) == digits)
            end++;

        return (text[start..end], end);
    }
}
