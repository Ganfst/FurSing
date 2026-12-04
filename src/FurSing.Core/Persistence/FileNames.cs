using System.Text;

namespace FurSing.Core.Persistence;

/// <summary>Utilidades para nombres de archivo.</summary>
public static class FileNames
{
    private const int MaxLength = 120;

    // Lista fija: Core es multiplataforma y Path.GetInvalidFileNameChars depende del sistema.
    private const string InvalidCharacters = "<>:\"/\\|?*";

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",

        // Windows también reserva las variantes con superíndice.
        "COM¹", "COM²", "COM³", "LPT¹", "LPT²", "LPT³",
    };

    /// <summary>
    /// Convierte un texto en un nombre de archivo de Windows sin extensión: los caracteres <c>&lt; &gt; : " / \ | ? *</c> y los de
    /// control (menores que U+0020) pasan a <c>_</c>; los grupos de espacios en blanco se reducen a un espacio; se quitan espacios
    /// y puntos de los extremos; se corta a 120 caracteres; si queda vacío se usa <paramref name="fallback"/>; y un nombre
    /// de dispositivo reservado (<c>CON</c>, <c>NUL</c>, <c>COM1</c>…, también seguido de espacios o de un punto) recibe un
    /// prefijo <c>_</c>.
    /// </summary>
    public static string Sanitize(string name, string fallback = "proyecto")
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fallback);

        var builder = new StringBuilder(name.Length);
        var previousWasSpace = false;
        foreach (var ch in name)
        {
            if (ch < ' ' || InvalidCharacters.Contains(ch))
            {
                builder.Append('_');
                previousWasSpace = false;
            }
            else if (char.IsWhiteSpace(ch))
            {
                if (!previousWasSpace)
                    builder.Append(' ');
                previousWasSpace = true;
            }
            else
            {
                builder.Append(ch);
                previousWasSpace = false;
            }
        }

        var result = Trim(builder.ToString());
        if (result.Length > MaxLength)
        {
            // No se parte un par sustituto: la mitad de un carácter no es un nombre válido.
            var length = char.IsHighSurrogate(result[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            result = Trim(result[..length]);
        }

        if (result.Length == 0)
            result = fallback;

        var dot = result.IndexOf('.');

        // Windows ignora los espacios que quedan antes del punto: «CON .txt» sigue siendo CON.
        var stem = (dot < 0 ? result : result[..dot]).TrimEnd(' ');
        return ReservedNames.Contains(stem) ? "_" + result : result;
    }

    private static string Trim(string value) => value.Trim(' ', '.');
}
