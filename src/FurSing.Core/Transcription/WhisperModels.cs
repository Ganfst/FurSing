namespace FurSing.Core.Transcription;

/// <summary>Los tres modelos, uno por nivel de calidad, y el paquete del programa, como datos.</summary>
public static class WhisperModels
{
    /// <summary>Nombre del programa dentro del paquete.</summary>
    public const string CliFileName = "whisper-cli.exe";

    private const string ModelHost = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";

    public static IReadOnlyList<WhisperModel> All { get; } =
    [
        new(TranscriptionQuality.Fast, "ggml-small-q5_1.bin", ModelHost + "ggml-small-q5_1.bin", 190_085_487,
            "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb", "small"),
        new(TranscriptionQuality.Medium, "ggml-medium-q5_0.bin", ModelHost + "ggml-medium-q5_0.bin", 539_212_467,
            "19fea4b380c3a618ec4723c3eef2eb785ffba0d0538cf43f8f235e7b3b34220f", "medium"),
        new(TranscriptionQuality.Faithful, "ggml-large-v2-q5_0.bin", ModelHost + "ggml-large-v2-q5_0.bin", 1_080_732_091,
            "3a214837221e4530dbc1fe8d734f302af393eb30bd0ed046042ebf4baf70f6f2", "large.v2"),
    ];

    public static WhisperEnginePackage Engine { get; } = new(
        "b5907",
        "whisper-bin-x64.zip",
        "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip",
        9_168_428,
        "ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b",
        "Release/",
        [
            CliFileName, "whisper.dll", "ggml.dll", "ggml-base.dll",
            "ggml-cpu-x64.dll", "ggml-cpu-sse42.dll", "ggml-cpu-sandybridge.dll", "ggml-cpu-haswell.dll",
            "ggml-cpu-alderlake.dll", "ggml-cpu-skylakex.dll", "ggml-cpu-cannonlake.dll",
            "ggml-cpu-cascadelake.dll", "ggml-cpu-icelake.dll",
        ]);

    public static WhisperModel For(TranscriptionQuality quality)
        => All.FirstOrDefault(model => model.Quality == quality)
           ?? throw new ArgumentOutOfRangeException(nameof(quality), quality, null);
}
