using SkiaSharp;

namespace FurSing.Rendering.Tests;

/// <summary>Conjunto de tipografías de reserva; solo usa puntos de código que cualquier máquina resuelve igual.</summary>
public class FontFallbackSetTests
{
    private const int NobodyHas = 0x10FFFD;

    [Fact]
    public void C1_face_lookup_is_called_once_per_code_point()
    {
        var calls = 0;
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) =>
        {
            calls++;
            return null;
        });

        for (var i = 0; i < 1000; i++)
            Assert.Equal(-1, set.FaceOf(NobodyHas));

        Assert.Equal(1, calls);
        Assert.Equal(0, set.FallbackCount);
    }

    [Fact]
    public void C2_runs_are_cached_by_text()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) => null);

        var first = set.Runs("hola\U0010FFFD");

        Assert.Same(first, set.Runs("hola\U0010FFFD"));
        Assert.Equal(new TextRun("hola\U0010FFFD", 0, false), Assert.Single(first));
    }

    [Fact]
    public void F10_language_tags_are_filtered()
    {
        string[]? seen = null;
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, ["es", " ", "und", "ES", "ja", "mul"], (_, hints) =>
        {
            seen = hints;
            return null;
        });

        set.FaceOf(NobodyHas);

        Assert.NotNull(seen);
        Assert.Equal(["es", "ja"], seen);
    }

    [Fact]
    public void F10_no_tags_reach_the_lookup_as_null()
    {
        var called = false;
        string[]? seen = ["x"];
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, hints) =>
        {
            called = true;
            seen = hints;
            return null;
        });

        set.FaceOf(NobodyHas);

        Assert.True(called);
        Assert.Null(seen);
    }

    [Fact]
    public void W1_measure_equals_the_sum_of_the_run_advances()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, []);
        using var primary = new SKFont(SKTypeface.Default, 80f);

        // Texto que solo necesita la principal: la misma llamada que antes del cambio.
        Assert.Equal(primary.MeasureText("Hola mundo"), set.Measure("Hola mundo", 80f));

        // Con ideogramas se compara con la suma a mano; si la máquina no tiene tipografía para ellos no hay nada que comparar.
        if (set.FaceOf(0x6F22) <= 0)
            return;

        using var other = SKFontManager.Default.MatchCharacter(SKTypeface.Default.FamilyName, SKFontStyle.Bold, null, 0x6F22);
        Assert.NotNull(other);
        using var otherFont = new SKFont(other, 80f);
        Assert.Equal(primary.MeasureText("a") + otherFont.MeasureText("漢") + primary.MeasureText("b"), set.Measure("a漢b", 80f), 0.01);
    }

    [Fact]
    public void Missing_characters_are_measured_with_the_primary_font()
    {
        using var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, [], (_, _) => null);
        using var primary = new SKFont(SKTypeface.Default, 80f);

        Assert.Equal(primary.MeasureText("\U0010FFFD"), set.Measure("\U0010FFFD", 80f));
        Assert.True(set.Measure("\U0010FFFD", 80f) > 0);
    }

    [Fact]
    public void Dispose_can_be_called_twice()
    {
        var set = new FontFallbackSet(SKTypeface.Default, SKFontStyle.Bold, []);
        set.Measure("Hola", 40f);

        set.Dispose();
        set.Dispose();
    }
}
