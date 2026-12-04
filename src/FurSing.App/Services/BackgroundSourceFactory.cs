using FurSing.Core.Model;
using FurSing.Media.Background;
using FurSing.Rendering;

namespace FurSing.App.Services;

/// <summary>La fábrica real: imágenes y pase de imágenes del motor de dibujo, y el video con FFmpeg.</summary>
public sealed class BackgroundSourceFactory : IBackgroundSourceFactory
{
    public IBackgroundSource? Create(KaraokeStyle style, string? ffmpegPath, int width, int height, int framesPerSecond, bool exportMode)
    {
        ArgumentNullException.ThrowIfNull(style);

        if (style.BackgroundMode != BackgroundMode.Video)
            return BackgroundSources.Create(style);

        if (string.IsNullOrEmpty(ffmpegPath) || string.IsNullOrEmpty(style.BackgroundVideo))
            return null;

        return new VideoBackgroundSource(ffmpegPath, style.BackgroundVideo, width, height, framesPerSecond, exportMode);
    }
}
