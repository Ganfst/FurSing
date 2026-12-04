namespace FurSing.Core.Settings;

/// <summary>Los ids del tema de la interfaz que se guardan en los ajustes.</summary>
public static class AppThemes
{
    public const string System = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    public static IReadOnlyList<string> All { get; } = [System, Light, Dark];

    /// <summary>El id tal cual si es válido; cualquier otro valor se repara a «system».</summary>
    public static string Normalize(string? id) =>
        All.FirstOrDefault(known => string.Equals(known, id, StringComparison.Ordinal)) ?? System;
}
