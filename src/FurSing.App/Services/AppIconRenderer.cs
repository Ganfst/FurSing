using System.IO;
using System.Reflection;
using FurSing.Core.Settings;
using SkiaSharp;

namespace FurSing.App.Services;

/// <summary>
/// Dibuja las variantes del icono de la aplicación y las empaqueta como un <c>.ico</c> en memoria.
/// No usa WPF: solo bytes, para que los tests no necesiten ninguna ventana.
/// </summary>
public static class AppIconRenderer
{
    private const string VioletIconResource = "FurSing.Assets.FurSing.ico";
    private const string VioletPngResource = "FurSing.Assets.FurSing.png";

    private static readonly SKColor Red = new(0xFF, 0x4D, 0x5E);
    private static readonly SKColor LightBars = new(0x6A, 0x43, 0xE0);

    // Fondo en diagonal (de arriba a la izquierda hacia abajo a la derecha), mitad iluminada de la barra y color de las barras.
    private static readonly Dictionary<string, (SKColor From, SKColor To, SKColor Highlight, SKColor Bars)> Variants = new()
    {
        [AppIconIds.Midnight] = (new(0x3B, 0x3F, 0x9E), new(0x14, 0x12, 0x3A), new(0xFF, 0x3B, 0x30), SKColors.White),
        [AppIconIds.Ember] = (new(0xFF, 0x7A, 0x6B), new(0xC2, 0x26, 0x4B), new(0xFF, 0xE3, 0xA3), SKColors.White),
        [AppIconIds.Graphite] = (new(0x6B, 0x68, 0x80), new(0x25, 0x23, 0x2F), new(0xFF, 0x3B, 0x30), SKColors.White),
        [AppIconIds.Aurora] = (new(0x2F, 0xD3, 0xB0), new(0x3B, 0x5B, 0xD6), Red, SKColors.White),
        [AppIconIds.Light] = (SKColors.White, new(0xE2, 0xDE, 0xF0), Red, LightBars),
    };

    /// <summary>Los tamaños que lleva cada icono, en píxeles.</summary>
    public static IReadOnlyList<int> Sizes { get; } = [16, 32, 48, 256];

    /// <summary>
    /// El icono completo (cuatro tamaños). La variante <c>violet</c> devuelve los bytes del <c>.ico</c> que se
    /// distribuye, sin tocar; un id desconocido se trata como <c>violet</c>.
    /// </summary>
    public static byte[] CreateIco(string iconId)
    {
        var id = AppIconIds.Normalize(iconId);
        if (id == AppIconIds.Violet)
            return ReadResource(VioletIconResource);

        var frames = Sizes.Select(size => (Size: size, Png: CreatePng(id, size))).ToList();
        return PackIco(frames);
    }

    /// <summary>Un cuadro del icono como PNG con transparencia, para las vistas previas y para empaquetar.</summary>
    public static byte[] CreatePng(string iconId, int pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pixels, 1);

        var id = AppIconIds.Normalize(iconId);
        return id == AppIconIds.Violet ? ResizeViolet(pixels) : Draw(id, pixels);
    }

    private static byte[] Draw(string id, int px)
    {
        var (from, to, highlight, bars) = Variants[id];

        using var surface = SKSurface.Create(new SKImageInfo(px, px, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        // La baldosa se mete medio píxel hacia dentro para que el borde no se corte.
        var tile = new SKRect(0.5f, 0.5f, px - 0.5f, px - 0.5f);
        var radius = px * 0.22f;
        using (var fill = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(px, px), [from, to], SKShaderTileMode.Clamp),
        })
        {
            canvas.DrawRoundRect(tile, radius, radius, fill);
        }

        if (id == AppIconIds.Light)
        {
            using var border = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1f, px / 64f),
                Color = LightBars,
            };
            canvas.DrawRoundRect(tile, radius, radius, border);
        }

        var barRadius = px * 0.045f;
        var left = px * 0.18f;
        var topBar = new SKRect(left, px * 0.38f, left + px * 0.64f, px * 0.38f + px * 0.09f);
        var bottomBar = new SKRect(left, px * 0.56f, left + px * 0.44f, px * 0.56f + px * 0.09f);

        using (var paint = new SKPaint { IsAntialias = true })
        {
            paint.Color = bars.WithAlpha((byte)(255 * 0.55));
            canvas.DrawRoundRect(bottomBar, barRadius, barRadius, paint);

            paint.Color = bars.WithAlpha((byte)(255 * 0.9));
            canvas.DrawRoundRect(topBar, barRadius, barRadius, paint);

            // La mitad izquierda de la barra de arriba es la parte ya cantada.
            canvas.Save();
            canvas.ClipRect(new SKRect(topBar.Left, topBar.Top, topBar.MidX, topBar.Bottom));
            paint.Color = highlight;
            canvas.DrawRoundRect(topBar, barRadius, barRadius, paint);
            canvas.Restore();
        }

        using var snapshot = surface.Snapshot();
        return Encode(snapshot);
    }

    private static byte[] ResizeViolet(int px)
    {
        using var source = SKBitmap.Decode(ReadResource(VioletPngResource));
        using var target = new SKBitmap(new SKImageInfo(px, px, SKColorType.Rgba8888, SKAlphaType.Premul));
        source.ScalePixels(target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = SKImage.FromBitmap(target);
        return Encode(image);
    }

    private static byte[] Encode(SKImage image)
    {
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>ICONDIR, una entrada por cuadro y los PNG, como los lee Windows desde Vista.</summary>
    private static byte[] PackIco(IReadOnlyList<(int Size, byte[] Png)> frames)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)frames.Count);

        var offset = 6 + 16 * frames.Count;
        foreach (var (size, png) in frames)
        {
            // En el directorio, 256 se escribe como 0.
            var dimension = (byte)(size >= 256 ? 0 : size);
            writer.Write(dimension);
            writer.Write(dimension);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(png.Length);
            writer.Write(offset);
            offset += png.Length;
        }

        foreach (var (_, png) in frames)
            writer.Write(png);

        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] ReadResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Falta el recurso incrustado {name}.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
