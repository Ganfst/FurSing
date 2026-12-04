using FurSing.App.Services;
using FurSing.Core.Model;
using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Fábrica de fondos falsa: no arranca FFmpeg nunca. Las imágenes se leen de verdad (así un archivo que no es una imagen
/// da <c>null</c>); un video existente da una fuente que solo cuenta cuántas veces se liberó.
/// </summary>
public sealed class FakeBackgroundSourceFactory : IBackgroundSourceFactory
{
    public List<FakeBackgroundSource> Created { get; } = [];

    public List<BackgroundRequest> Requests { get; } = [];

    /// <summary>Hace fallar la creación del fondo de la exportación, como lo haría un fallo real al abrirlo.</summary>
    public bool ThrowOnExport { get; set; }

    public IBackgroundSource? Create(KaraokeStyle style, string? ffmpegPath, int width, int height, int framesPerSecond, bool exportMode)
    {
        var request = new BackgroundRequest(
            style.BackgroundMode, style.Background, [.. style.BackgroundImages], style.BackgroundVideo,
            style.SlideSeconds, style.SlideTransitionMs, ffmpegPath, width, height, framesPerSecond, exportMode);
        Requests.Add(request);
        if (exportMode && ThrowOnExport)
            throw new InvalidOperationException("No se pudo crear el fondo.");

        IBackgroundSource? inner = style.BackgroundMode switch
        {
            BackgroundMode.Video => !string.IsNullOrEmpty(ffmpegPath) && File.Exists(style.BackgroundVideo) ? new NullSource() : null,
            _ => BackgroundSources.Create(style),
        };
        if (inner is null)
            return null;

        var source = new FakeBackgroundSource(inner) { Request = request };
        Created.Add(source);
        return source;
    }

    private sealed class NullSource : IBackgroundSource
    {
        public bool Draw(SKCanvas canvas, int width, int height, int timeMs) => false;

        public void Dispose()
        {
        }
    }
}

public sealed record BackgroundRequest(
    BackgroundMode Mode,
    string? Image,
    IReadOnlyList<string> Images,
    string? Video,
    double SlideSeconds,
    int SlideTransitionMs,
    string? FfmpegPath,
    int Width,
    int Height,
    int FramesPerSecond,
    bool ExportMode);
