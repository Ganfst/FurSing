using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>Espacio extra entre letras: lo que se mide es lo que se dibuja.</summary>
public class LetterSpacingTests
{
    // La misma elección que hace el renderizador: la familia pedida o, si no existe, la de reserva del sistema.
    private static SKTypeface MainTypeface()
    {
        var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        if (typeface is not null && string.Equals(typeface.FamilyName, "Segoe UI", StringComparison.OrdinalIgnoreCase))
            return typeface;

        typeface?.Dispose();
        return SKTypeface.Default;
    }

    [Fact]
    public void Clusters_split_a_word_by_characters_and_never_split_an_accent_from_its_letter()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) => null);

        Assert.Equal(4, set.Clusters("hola").Count);
        Assert.Equal(["h", "ó", "l"], set.Clusters("hól").Select(c => c.Text.Normalize(System.Text.NormalizationForm.FormC)));
        Assert.Same(set.Clusters("hola"), set.Clusters("hola"));
        Assert.Empty(set.Clusters(""));
    }

    [Fact]
    public void Spaced_width_is_the_sum_of_the_clusters_plus_the_spacing_between_them()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) => null);
        var clusters = set.Clusters("Hola");
        var sum = 0f;
        foreach (var cluster in clusters)
            sum += set.GetFont(cluster.Face, 50f).MeasureText(cluster.Text);

        Assert.Equal(sum, set.MeasureSpaced("Hola", 50f, 0f), 3);
        Assert.Equal(sum + 3 * 7.5f, set.MeasureSpaced("Hola", 50f, 7.5f), 3);
        Assert.Equal(sum - 3 * 2f, set.MeasureSpaced("Hola", 50f, -2f), 3);
    }

    [Fact]
    public void A_single_character_gets_no_extra_space()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) => null);

        Assert.Equal(set.MeasureSpaced("H", 50f, 0f), set.MeasureSpaced("H", 50f, 40f));
        Assert.Equal(0f, set.MeasureSpaced("", 50f, 40f));
    }

    [Fact]
    public void Drawn_highlight_ends_where_the_measured_word_ends()
    {
        var word = Line(true, Word("HHHH", 1000, 2000));
        var style = new KaraokeStyle
        {
            FontSize = 160, LinesToDisplay = 1, LetterSpacing = 15, HighlightColor = new RgbColor(255, 0, 0), OutlineWidth = 0,
        };
        using var typeface = MainTypeface();
        using var set = new FontFallbackSet(typeface, SKFontStyle.Bold, []);
        var page = LyricPager.BuildPages([word], 1)[0];
        var layout = FrameLayout.Compute(
            page, [word], style, 640, 360, (text, size) => set.MeasureSpaced(text, size, TextLook.LetterSpacing(style, size)));
        var placed = layout.Lines[0].Words[0];

        using var done = RenderFrame(640, 360, [word], style, 2000);
        var red = Bounds(done, IsRed);

        Assert.NotNull(red);
        var tolerance = layout.FontSize * 0.12f;
        Assert.InRange(red!.Value.Left, placed.X - tolerance, placed.X + tolerance);
        Assert.InRange(red.Value.Right, placed.X + placed.Width - tolerance, placed.X + placed.Width + tolerance);
    }
}
