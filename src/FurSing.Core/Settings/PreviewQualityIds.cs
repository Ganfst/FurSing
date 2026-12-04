namespace FurSing.Core.Settings;

/// <summary>Los ids de la calidad de la vista previa y las tasas de cuadros que se guardan en los ajustes.</summary>
public static class PreviewQualityIds
{
    public const string Original = "original";
    public const string Half = "half";
    public const string Quarter = "quarter";

    public const int DefaultFps = 30;

    public static IReadOnlyList<string> All { get; } = [Original, Half, Quarter];

    public static IReadOnlyList<int> FpsOptions { get; } = [15, 24, 30, 60];

    /// <summary>El id tal cual si es válido; cualquier otro valor se repara a «original».</summary>
    public static string Normalize(string? id) =>
        All.FirstOrDefault(known => string.Equals(known, id, StringComparison.Ordinal)) ?? Original;

    /// <summary>La tasa tal cual si es una de las ofrecidas; cualquier otra se repara a 30.</summary>
    public static int NormalizeFps(int fps) => FpsOptions.Contains(fps) ? fps : DefaultFps;
}
