using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.App.Tests.Fakes;

/// <summary>Una fuente que cuenta cuántas veces se la libera y cuántas veces se le pide dibujar.</summary>
public sealed class FakeBackgroundSource(IBackgroundSource inner) : IBackgroundSource
{
    /// <summary>Con qué se pidió esta fuente.</summary>
    public BackgroundRequest? Request { get; init; }

    public int DisposeCount { get; private set; }

    public int DrawCount { get; private set; }

    public bool Draw(SKCanvas canvas, int width, int height, int timeMs)
    {
        DrawCount++;
        return DisposeCount == 0 && inner.Draw(canvas, width, height, timeMs);
    }

    public void Dispose()
    {
        DisposeCount++;
        inner.Dispose();
    }
}
