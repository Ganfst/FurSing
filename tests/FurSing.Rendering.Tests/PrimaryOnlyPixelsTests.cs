using System.Security.Cryptography;
using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Fija los píxeles del texto que solo necesita la fuente principal, tal como los dibujaba el renderizador anterior a M9.</summary>
public class PrimaryOnlyPixelsTests
{
    // Calculados con el código previo al cambio, con Segoe UI en negrita; en una máquina sin esa fuente no se comparan.
    private static readonly (int TimeMs, string Hash)[] Golden =
    [
        (9000, "5E9D8B49A3776F0DD760850F048C088405A3896C0025CEFA150882F4D0758DE7"),
        (10200, "D06FE2CC19AF92FE887A29CAFA1230E9FE64C8AF9BD468CDD4A07025C7E4707B"),
        (11000, "41C1B3A4AF9D6129A2460025B0B32D60C7D6A04C7D8ABA6EE35ED2CBAF5997EF"),
        (12250, "A2E4E2CB524CCCE41181DE43CD101B5A8B8B552921710E0EED6DD2701E9B5FA4"),
        (21000, "61E74FAF61E16162701BB119911DEF9CAE0FEF35AE857ED715FE42F101DBD51F"),
    ];

    private static bool HasSegoeUi()
    {
        using var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        return typeface is not null && string.Equals(typeface.FamilyName, "Segoe UI", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Primary_only_text_keeps_the_pixels_of_the_previous_renderer()
    {
        if (!HasSegoeUi())
            return;

        var style = new KaraokeStyle { FontFamily = "Segoe UI", LinesToDisplay = 2 };
        var lines = SongE1();

        foreach (var (timeMs, hash) in Golden)
        {
            using var bitmap = RenderFrame(640, 360, lines, style, timeMs);
            Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(bitmap.Bytes)));
        }
    }
}
