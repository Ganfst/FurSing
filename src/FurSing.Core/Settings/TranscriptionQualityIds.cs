using FurSing.Core.Transcription;

namespace FurSing.Core.Settings;

/// <summary>Los ids con que se guarda en los ajustes el nivel de la transcripción automática.</summary>
public static class TranscriptionQualityIds
{
    public const string Fast = "fast";
    public const string Medium = "medium";
    public const string Faithful = "faithful";

    public static IReadOnlyList<string> All { get; } = [Fast, Medium, Faithful];

    /// <summary>El id tal cual si es válido; cualquier otro valor se repara a «medium».</summary>
    public static string Normalize(string? id) =>
        All.FirstOrDefault(known => string.Equals(known, id, StringComparison.Ordinal)) ?? Medium;

    public static string ToId(TranscriptionQuality quality) => quality switch
    {
        TranscriptionQuality.Fast => Fast,
        TranscriptionQuality.Faithful => Faithful,
        _ => Medium,
    };

    public static TranscriptionQuality FromId(string? id) => Normalize(id) switch
    {
        Fast => TranscriptionQuality.Fast,
        Faithful => TranscriptionQuality.Faithful,
        _ => TranscriptionQuality.Medium,
    };
}
