using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace FurSing.App.Timeline;

/// <summary>
/// Superficie de dibujo de SkiaSharp dentro de WPF. Dibuja sobre un mapa de bits con la densidad de
/// la pantalla y avisa con <see cref="Draw"/> para que quien la usa pinte, en píxeles independientes
/// del dispositivo. Se repinta con <see cref="UIElement.InvalidateVisual"/>.
/// </summary>
public sealed class SkiaCanvas : FrameworkElement
{
    private WriteableBitmap? _bitmap;

    /// <summary>Hay que pintar: el lienzo, ya escalado, y el ancho y el alto disponibles.</summary>
    public event Action<SKCanvas, double, double>? Draw;

    // El mapa de bits lleva la densidad de la pantalla en que se creó: al cambiar de monitor se rehace.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _bitmap = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (ActualWidth < 1 || ActualHeight < 1)
            return;

        var dpi = VisualTreeHelper.GetDpi(this);
        var width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);

        if (_bitmap is null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
            _bitmap = new WriteableBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32, null);

        _bitmap.Lock();
        try
        {
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, _bitmap.BackBuffer, _bitmap.BackBufferStride);
            var canvas = surface.Canvas;

            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)dpi.DpiScaleX, (float)dpi.DpiScaleY);
            Draw?.Invoke(canvas, ActualWidth, ActualHeight);
            canvas.Flush();

            _bitmap.AddDirtyRect(new Int32Rect(0, 0, width, height));
        }
        finally
        {
            _bitmap.Unlock();
        }

        drawingContext.DrawImage(_bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
    }

    // Toda la superficie recibe el ratón, también donde no se ha pintado nada.
    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters) =>
        new PointHitTestResult(this, hitTestParameters.HitPoint);
}
