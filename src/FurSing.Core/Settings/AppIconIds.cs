namespace FurSing.Core.Settings;

/// <summary>Los ids de las variantes del icono de la aplicación que se guardan en los ajustes.</summary>
public static class AppIconIds
{
    public const string Violet = "violet";
    public const string Midnight = "midnight";
    public const string Ember = "ember";
    public const string Graphite = "graphite";
    public const string Aurora = "aurora";
    public const string Light = "light";

    public static IReadOnlyList<string> All { get; } = [Violet, Midnight, Ember, Graphite, Aurora, Light];

    /// <summary>El id tal cual si es válido; cualquier otro valor se repara a «violet».</summary>
    public static string Normalize(string? id) =>
        All.FirstOrDefault(known => string.Equals(known, id, StringComparison.Ordinal)) ?? Violet;
}
