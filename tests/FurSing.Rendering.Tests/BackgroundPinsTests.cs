using System.Security.Cryptography;
using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>
/// Fija los píxeles del fondo predeterminado y del fondo con una imagen tal como se dibujaban antes de añadir las
/// fuentes de fondo. Sin letra, así que no dependen de las fuentes instaladas.
/// </summary>
public class BackgroundPinsTests
{
    private const string GradientHash = "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C";
    private const string ImageHash = "8C0614CB077CA30BA918442B54E064BABD1E4F0CED3F83F6721640176B6119D2";

    internal static SKImage Pattern() => MakeImage(
    [
        [new SKColor(200, 30, 30), new SKColor(30, 200, 30), new SKColor(30, 30, 200)],
        [new SKColor(250, 250, 0), new SKColor(10, 10, 10), new SKColor(240, 240, 240)],
    ]);

    private static string HashOf(SKBitmap bitmap) => Convert.ToHexString(SHA256.HashData(bitmap.Bytes));

    [Fact]
    public void Default_background_keeps_its_pixels()
    {
        using var bitmap = RenderFrame(640, 360, [], new KaraokeStyle(), 0);
        Assert.Equal(GradientHash, HashOf(bitmap));
    }

    [Fact]
    public void Image_background_keeps_its_pixels()
    {
        using var image = Pattern();
        using var bitmap = RenderFrame(640, 360, [], new KaraokeStyle(), 0, image);
        Assert.Equal(ImageHash, HashOf(bitmap));
    }

    [Fact]
    public void Project_overload_draws_the_same_backgrounds()
    {
        using var image = Pattern();
        var project = new KaraokeProject();
        project.TitleCard.Enabled = false;
        using var plain = RenderProject(640, 360, project, 0);
        using var withImage = RenderProject(640, 360, project, 0, image);
        Assert.Equal(GradientHash, HashOf(plain));
        Assert.Equal(ImageHash, HashOf(withImage));
    }
}
