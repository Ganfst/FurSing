using System.Globalization;

namespace FurSing.Core.Model;

/// <summary>Color opaco. Su forma de texto es <c>#RRGGBB</c>.</summary>
public readonly record struct RgbColor(byte R, byte G, byte B)
{
    public static RgbColor Parse(string text) =>
        TryParse(text, out var color)
            ? color
            : throw new FormatException($"Color no válido: '{text}'. Se esperaba el formato #RRGGBB.");

    public static bool TryParse(string? text, out RgbColor color)
    {
        color = default;
        if (text is not { Length: 7 } || text[0] != '#')
            return false;

        if (!TryParseChannel(text.AsSpan(1, 2), out var r)
            || !TryParseChannel(text.AsSpan(3, 2), out var g)
            || !TryParseChannel(text.AsSpan(5, 2), out var b))
            return false;

        color = new RgbColor(r, g, b);
        return true;
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    private static bool TryParseChannel(ReadOnlySpan<char> hex, out byte value) =>
        byte.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
}
