using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Rendering.Tests.Contract.ContractKit;

namespace FurSing.Rendering.Tests.Contract;

public class LayoutContractTests
{
    private const float Tol = 0.01f;

    private static List<LyricLine> TwoLines() =>
    [
        L(false, W("Hola", 1000, 1500), W("mundo", 1500, 2000)),
        L(false, W("ab", 2000, 2500)),
    ];

    private static FrameLayout Layout(List<LyricLine> lines, KaraokeStyle style, int w, int h, int perPage = 4, int pageIndex = 0)
    {
        var page = LyricPager.BuildPages(lines, perPage)[pageIndex];
        return FrameLayout.Compute(page, lines, style, w, h, FakeMeasure);
    }

    [Theory]
    [InlineData(1080, 64.0)]
    [InlineData(720, 42.6667)]
    [InlineData(540, 32.0)]
    [InlineData(2160, 128.0)]
    public void L1_FontSizeScalesWithHeight(int h, double expected)
    {
        // escala = h / 1080; tamaño = 64 * escala.
        var l = Layout(TwoLines(), new KaraokeStyle(), h * 16 / 9, h);
        Assert.Equal(expected, l.FontSize, 3);
    }

    [Fact]
    public void L1_CustomFontSize()
    {
        // 100 * 720 / 1080 = 66.667.
        var l = Layout(TwoLines(), new KaraokeStyle { FontSize = 100 }, 1280, 720);
        Assert.Equal(66.6667, l.FontSize, 3);
    }

    [Fact]
    public void L2_RowsCentredVertically_1080()
    {
        // Fila = 64 * 1.2 = 76.8; 2 filas = 153.6; top = (1080 - 153.6) / 2 = 463.2; fila 1 = 540.
        var l = Layout(TwoLines(), new KaraokeStyle(), 1920, 1080);
        Assert.Equal(2, l.Lines.Count);
        Assert.Equal(0, l.Lines[0].Line);
        Assert.Equal(1, l.Lines[1].Line);
        Assert.Equal(463.2f, l.Lines[0].RowTop, Tol);
        Assert.Equal(540.0f, l.Lines[1].RowTop, Tol);
        Assert.Equal(76.8f, l.Lines[0].RowHeight, Tol);
    }

    [Fact]
    public void L2_RowsAt720()
    {
        // base = 64 * 2/3 = 42.667; fila = 51.2; top = (720 - 102.4) / 2 = 308.8; fila 1 = 360.
        var l = Layout(TwoLines(), new KaraokeStyle(), 1280, 720);
        Assert.Equal(308.8f, l.Lines[0].RowTop, Tol);
        Assert.Equal(360.0f, l.Lines[1].RowTop, Tol);
        Assert.Equal(51.2f, l.Lines[0].RowHeight, Tol);
    }

    [Fact]
    public void L2_FewerLinesThanRows_KeepRowPosition()
    {
        // Página de una sola línea con 4 filas: top = (1080 - 4 * 76.8) / 2 = 386.4; la línea sigue en la fila 0.
        var lines = TwoLines();
        var one = Layout(lines, new KaraokeStyle { LinesToDisplay = 4 }, 1920, 1080, 1, 1);
        Assert.Single(one.Lines);
        Assert.Equal(386.4f, one.Lines[0].RowTop, Tol);
        var full = Layout(lines, new KaraokeStyle { LinesToDisplay = 4 }, 1920, 1080, 4, 0);
        Assert.Equal(386.4f, full.Lines[0].RowTop, Tol);
        Assert.Equal(386.4f + 76.8f, full.Lines[1].RowTop, Tol);
    }

    [Theory]
    [InlineData(0, 501.6)]   // se fija a 1: (1080 - 76.8) / 2
    [InlineData(-3, 501.6)]
    [InlineData(1, 501.6)]
    [InlineData(4, 386.4)]   // (1080 - 307.2) / 2
    [InlineData(9, 386.4)]   // se fija a 4
    public void L2_LinesToDisplayClamped(int requested, double expectedTop)
    {
        var l = Layout(TwoLines(), new KaraokeStyle { LinesToDisplay = requested }, 1920, 1080);
        Assert.Equal((float)expectedTop, l.Lines[0].RowTop, Tol);
    }

    [Fact]
    public void L2_LineSpacingChangesRowHeight()
    {
        // fila = 64 * 2.0 = 128; top = (1080 - 256) / 2 = 412; fila 1 = 540.
        var l = Layout(TwoLines(), new KaraokeStyle { LineSpacing = 2.0 }, 1920, 1080);
        Assert.Equal(128f, l.Lines[0].RowHeight, Tol);
        Assert.Equal(412f, l.Lines[0].RowTop, Tol);
        Assert.Equal(540f, l.Lines[1].RowTop, Tol);
    }

    [Fact]
    public void L2_EmptyLineSkipped_NextLineSitsInNextRow()
    {
        // L0 con palabras, L1 vacía, L2 con palabras: la línea 2 ocupa la fila 1 (no la 2).
        var lines = new List<LyricLine>
        {
            L(false, W("a", 0, 100)), L(false), L(false, W("b", 200, 300)),
        };
        var l = Layout(lines, new KaraokeStyle { LinesToDisplay = 4 }, 1920, 1080, 4);
        Assert.Equal(2, l.Lines.Count);
        Assert.Equal(0, l.Lines[0].Line);
        Assert.Equal(2, l.Lines[1].Line);
        Assert.Equal(l.Lines[0].RowTop + 76.8f, l.Lines[1].RowTop, Tol);
    }

    [Fact]
    public void L3L5_CenterAlignment()
    {
        // "Hola mundo" a 64: 4*32 + 32 + 5*32 = 320. X = (1920 - 320) / 2 = 800; segunda palabra = 800 + 128 + 32 = 960.
        var l = Layout(TwoLines(), new KaraokeStyle { Alignment = LyricsAlignment.Center }, 1920, 1080);
        var words = l.Lines[0].Words;
        Assert.Equal(800f, words[0].X, Tol);
        Assert.Equal(128f, words[0].Width, Tol);
        Assert.Equal(960f, words[1].X, Tol);
        Assert.Equal(160f, words[1].Width, Tol);
        // "ab": ancho 64; X = (1920 - 64) / 2 = 928.
        Assert.Equal(928f, l.Lines[1].Words[0].X, Tol);
    }

    [Fact]
    public void L3L5_LeftAlignment()
    {
        // Margen = 6 % de 1920 = 115.2; segunda palabra = 115.2 + 128 + 32 = 275.2.
        var l = Layout(TwoLines(), new KaraokeStyle { Alignment = LyricsAlignment.Left }, 1920, 1080);
        Assert.Equal(115.2f, l.Lines[0].Words[0].X, Tol);
        Assert.Equal(275.2f, l.Lines[0].Words[1].X, Tol);
        Assert.Equal(115.2f, l.Lines[1].Words[0].X, Tol);
    }

    [Fact]
    public void L3L5_RightAlignment()
    {
        // X = 1920 - 115.2 - 320 = 1484.8; segunda palabra = 1484.8 + 160 = 1644.8 (termina en 1804.8 = 1920 - 115.2).
        var l = Layout(TwoLines(), new KaraokeStyle { Alignment = LyricsAlignment.Right }, 1920, 1080);
        Assert.Equal(1484.8f, l.Lines[0].Words[0].X, Tol);
        Assert.Equal(1644.8f, l.Lines[0].Words[1].X, Tol);
        Assert.Equal(1920f - 115.2f, l.Lines[0].Words[1].X + l.Lines[0].Words[1].Width, Tol);
        // "ab": X = 1920 - 115.2 - 64 = 1740.8.
        Assert.Equal(1740.8f, l.Lines[1].Words[0].X, Tol);
    }

    [Fact]
    public void L3_MarginDependsOnWidth_NotHeight()
    {
        // Ancho 1000: margen 60. Alto 500: escala 500/1080, fuente 29.63; "ab" mide 29.63.
        var l = Layout(TwoLines(), new KaraokeStyle { Alignment = LyricsAlignment.Left }, 1000, 500);
        Assert.Equal(60f, l.Lines[0].Words[0].X, Tol);
    }

    [Fact]
    public void L5_WordsCarryReferencesAndText()
    {
        var l = Layout(TwoLines(), new KaraokeStyle(), 1920, 1080);
        Assert.Equal(new WordRef(0, 0), l.Lines[0].Words[0].Word);
        Assert.Equal(new WordRef(0, 1), l.Lines[0].Words[1].Word);
        Assert.Equal(new WordRef(1, 0), l.Lines[1].Words[0].Word);
        Assert.Equal("Hola", l.Lines[0].Words[0].Text);
        Assert.Equal("mundo", l.Lines[0].Words[1].Text);
    }

    [Fact]
    public void L5_UnsyncedWordsAreStillPlaced()
    {
        var lines = new List<LyricLine> { L(false, W("a", 0, 100), W("b"), W("c", 200, 300)) };
        var l = Layout(lines, new KaraokeStyle { Alignment = LyricsAlignment.Left }, 1920, 1080);
        Assert.Equal(3, l.Lines[0].Words.Count);
        // Cada letra 32 de ancho, espacio 32: X = 115.2, 179.2, 243.2.
        Assert.Equal(179.2f, l.Lines[0].Words[1].X, Tol);
        Assert.Equal(243.2f, l.Lines[0].Words[2].X, Tol);
    }

    [Fact]
    public void L4_ShrinksWholePageToFitWidestLine()
    {
        // Línea 0: 100 letras = 3200 de ancho a 64; útil = 1920 * 0.88 = 1689.6.
        // Tamaño = 64 * 1689.6 / 3200 = 33.792 (por encima del suelo 25.6). Filas intactas.
        var lines = new List<LyricLine>
        {
            L(false, W(new string('x', 100), 0, 100)), L(false, W("ab", 200, 300)),
        };
        var l = Layout(lines, new KaraokeStyle(), 1920, 1080);
        Assert.Equal(33.792f, l.FontSize, Tol);
        Assert.Equal(463.2f, l.Lines[0].RowTop, Tol);
        Assert.Equal(76.8f, l.Lines[0].RowHeight, Tol);
        Assert.Equal(540.0f, l.Lines[1].RowTop, Tol);
        // La línea corta usa el tamaño reducido: ancho 33.792; X = (1920 - 33.792) / 2 = 943.104.
        Assert.Equal(33.792f, l.Lines[1].Words[0].Width, Tol);
        Assert.Equal(943.104f, l.Lines[1].Words[0].X, Tol);
        // La línea larga ocupa exactamente el ancho útil: X = (1920 - 1689.6) / 2 = 115.2.
        Assert.Equal(115.2f, l.Lines[0].Words[0].X, Tol);
        Assert.Equal(1689.6f, l.Lines[0].Words[0].Width, 0.05f);
    }

    [Fact]
    public void L4_ShrinkIncludesSpaces()
    {
        // 50 palabras de 1 letra: 50*32 + 49*32 = 3168 a 64. Tamaño = 64 * 1689.6 / 3168 = 34.133.
        var words = Enumerable.Range(0, 50).Select(i => W("x", i * 10, i * 10 + 5)).ToArray();
        var l = Layout([L(false, words)], new KaraokeStyle(), 1920, 1080);
        Assert.Equal(34.1333f, l.FontSize, 0.01f);
        var last = l.Lines[0].Words[^1];
        Assert.Equal(1920f - 115.2f, last.X + last.Width, 0.05f);
    }

    [Fact]
    public void L4_FloorIsFortyPercentOfBase()
    {
        // 400 letras = 12800; la proporción 0.132 < 0.4: tamaño = 64 * 0.4 = 25.6.
        var lines = new List<LyricLine> { L(false, W(new string('x', 400), 0, 100)) };
        var l = Layout(lines, new KaraokeStyle(), 1920, 1080);
        Assert.Equal(25.6f, l.FontSize, Tol);
    }

    [Fact]
    public void L4_FloorScalesWithBase_At720()
    {
        // Base 42.667; suelo = 17.067.
        var lines = new List<LyricLine> { L(false, W(new string('x', 400), 0, 100)) };
        var l = Layout(lines, new KaraokeStyle(), 1280, 720);
        Assert.Equal(17.0667f, l.FontSize, Tol);
    }

    [Fact]
    public void L4_ExactlyFits_NoShrink()
    {
        // Ancho 1600: útil 1408 = 44 letras * 32. No hay reducción.
        var lines = new List<LyricLine> { L(false, W(new string('x', 44), 0, 100)) };
        var l = Layout(lines, new KaraokeStyle(), 1600, 900);
        // Alto 900: base = 64 * 900/1080 = 53.333; ancho de la línea = 44 * 26.667 = 1173.3 < 1408: sin reducción.
        Assert.Equal(53.3333f, l.FontSize, Tol);
    }

    [Fact]
    public void L4_JustOverUsable_ShrinksSlightly()
    {
        // Alto 1080, ancho 1500: útil 1320; 42 letras = 1344 > 1320: tamaño = 64 * 1320 / 1344 = 62.857.
        var lines = new List<LyricLine> { L(false, W(new string('x', 42), 0, 100)) };
        var l = Layout(lines, new KaraokeStyle(), 1500, 1080);
        Assert.Equal(62.8571f, l.FontSize, 0.01f);
    }

    [Fact]
    public void L4_ShrinkUsesOnlyLinesOfThePage()
    {
        // La línea larga está en la página 1 (1 línea por página); la página 0 no se reduce.
        var lines = new List<LyricLine>
        {
            L(false, W("ab", 0, 100)), L(false, W(new string('x', 100), 5000, 5100)),
        };
        var p0 = Layout(lines, new KaraokeStyle(), 1920, 1080, 1, 0);
        var p1 = Layout(lines, new KaraokeStyle(), 1920, 1080, 1, 1);
        Assert.Equal(64f, p0.FontSize, Tol);
        Assert.Equal(33.792f, p1.FontSize, Tol);
    }

    [Fact]
    public void Layout_SinglePageSingleWord_Centred()
    {
        var lines = new List<LyricLine> { L(false, W("abcd", 0, 100)) };
        var l = Layout(lines, new KaraokeStyle(), 800, 600);
        // base = 64 * 600/1080 = 35.556; ancho = 4 * 17.778 = 71.11; X = (800 - 71.11) / 2 = 364.44.
        Assert.Equal(364.444f, l.Lines[0].Words[0].X, 0.02f);
    }
}
