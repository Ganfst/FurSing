using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>Fuentes instaladas en el equipo.</summary>
public static class FontCatalog
{
    /// <summary>Familias instaladas, sin repetir y ordenadas según la cultura actual.</summary>
    public static IReadOnlyList<string> GetInstalledFamilies() =>
        SKFontManager.Default.FontFamilies
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.CurrentCulture)
            .ToArray();
}
