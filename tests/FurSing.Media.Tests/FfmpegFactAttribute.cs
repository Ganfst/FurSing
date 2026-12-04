using FurSing.Media.Export;

namespace FurSing.Media.Tests;

/// <summary>Prueba de integración que se omite si no hay ffmpeg en el PATH.</summary>
public sealed class FfmpegFactAttribute : FactAttribute
{
    public static string? FfmpegPath { get; } =
        FfmpegLocator.Find(Path.Combine(Path.GetTempPath(), "fursing-sin-ffmpeg"), Environment.GetEnvironmentVariable("PATH"));

    public static string? FfprobePath { get; } = FfmpegPath is null
        ? null
        : Path.Combine(Path.GetDirectoryName(FfmpegPath)!, "ffprobe.exe") is var probe && File.Exists(probe) ? probe : null;

    /// <summary>Si es <c>true</c>, la prueba también necesita ffprobe.exe junto a ffmpeg.exe.</summary>
    public bool NeedsFfprobe { get; init; }

    public override string? Skip
    {
        get => FfmpegPath is null
            ? "Se omite: ffmpeg.exe no está en el PATH de esta máquina."
            : NeedsFfprobe && FfprobePath is null ? "Se omite: falta ffprobe.exe junto a ffmpeg.exe." : base.Skip;
        set => base.Skip = value;
    }
}
