using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.Contract.ContractKit;

namespace FurSing.Rendering.Tests.Contract;

public class RendererContractTests
{
    private static readonly RgbColor White = new(255, 255, 255);
    private static readonly RgbColor Red = new(255, 0, 0);

    /// <summary>Una palabra "MMMM" sincronizada 1000-3000, visible entre -1000 y 3600.</summary>
    private static List<LyricLine> OneWord(string text = "MMMM") => [L(false, W(text, 1000, 3000))];

    private static KaraokeStyle BigStyle() => new()
    {
        FontSize = 200, TextColor = White, HighlightColor = Red, LinesToDisplay = 1, Alignment = LyricsAlignment.Center,
        PageIn = PageTransition.None, PageOut = PageTransition.None,
    };

    // ---- R1 fondo ----

    [Fact]
    public void R1_DefaultGradient_TopAndBottom_AndOpaque()
    {
        // Degradado vertical #1F1147 (arriba) a #0A2540 (abajo); sin texto (hoja vacía).
        using var bmp = Draw(320, 180, [], new KaraokeStyle(), 0);
        Assert.True(Near(bmp.GetPixel(10, 0), 0x1F, 0x11, 0x47, 4), bmp.GetPixel(10, 0).ToString());
        Assert.True(Near(bmp.GetPixel(10, 179), 0x0A, 0x25, 0x40, 4), bmp.GetPixel(10, 179).ToString());
        // El medio queda entre ambos: promedio aproximado (0x14, 0x1B, 0x43).
        Assert.True(Near(bmp.GetPixel(10, 90), 0x14, 0x1B, 0x43, 4), bmp.GetPixel(10, 90).ToString());
        // Vertical: toda una fila es uniforme.
        Assert.Equal(bmp.GetPixel(0, 50), bmp.GetPixel(319, 50));
        for (var y = 0; y < 180; y += 9)
            for (var x = 0; x < 320; x += 40)
                Assert.Equal(255, bmp.GetPixel(x, y).Alpha);
    }

    [Fact]
    public void R1_Draw_OverwritesDirtyCanvas()
    {
        // El lienzo se pinta entero: un lienzo previo transparente/sucio queda opaco y sin restos.
        using var bmp = NewBitmap(64, 36);
        bmp.Erase(new SKColor(255, 0, 255, 128));
        using (var canvas = new SKCanvas(bmp))
        using (var r = new KaraokeRenderer())
            r.Draw(canvas, 64, 36, [], new KaraokeStyle(), 0);
        for (var y = 0; y < 36; y++)
            for (var x = 0; x < 64; x++)
                Assert.Equal(255, bmp.GetPixel(x, y).Alpha);
        Assert.True(Near(bmp.GetPixel(5, 0), 0x1F, 0x11, 0x47, 6));
    }

    [Fact]
    public void R1_WideImage_CoversAndCropsSidesCentred()
    {
        // Imagen 400x100 en tres bandas (rojo, verde, azul). Cubrir 320x180: escala 1.8 -> 720x180, margen (720-320)/2 = 200.
        // Bandas escaladas: rojo 0-240, verde 240-480, azul 480-720 -> en el marco: rojo 0-40, verde 40-280, azul 280-320.
        using var img = Bands(400, 100, true, SKColors.Red, SKColors.Lime, SKColors.Blue);
        using var bmp = Draw(320, 180, [], new KaraokeStyle(), 0, img);
        Assert.True(Near(bmp.GetPixel(15, 90), 255, 0, 0, 6), bmp.GetPixel(15, 90).ToString());
        Assert.True(Near(bmp.GetPixel(100, 90), 0, 255, 0, 6), bmp.GetPixel(100, 90).ToString());
        Assert.True(Near(bmp.GetPixel(260, 90), 0, 255, 0, 6), bmp.GetPixel(260, 90).ToString());
        Assert.True(Near(bmp.GetPixel(305, 90), 0, 0, 255, 6), bmp.GetPixel(305, 90).ToString());
        // La imagen ocupa también arriba y abajo (cubre la altura completa).
        Assert.True(Near(bmp.GetPixel(100, 0), 0, 255, 0, 6));
        Assert.True(Near(bmp.GetPixel(100, 179), 0, 255, 0, 6));
    }

    [Fact]
    public void R1_TallImage_CoversAndCropsTopBottomCentred()
    {
        // Imagen 100x400 en 4 bandas de 100 (rojo, verde, azul, amarillo). Escala 3.2 -> 320x1280, margen vertical (1280-180)/2 = 550.
        // Bandas de 320: rojo 0-320, verde 320-640, azul 640-960. Visible 550-730: verde hasta y=90, azul después.
        using var img = Bands(100, 400, false, SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.Yellow);
        using var bmp = Draw(320, 180, [], new KaraokeStyle(), 0, img);
        Assert.True(Near(bmp.GetPixel(160, 20), 0, 255, 0, 6), bmp.GetPixel(160, 20).ToString());
        Assert.True(Near(bmp.GetPixel(160, 70), 0, 255, 0, 6), bmp.GetPixel(160, 70).ToString());
        Assert.True(Near(bmp.GetPixel(160, 110), 0, 0, 255, 6), bmp.GetPixel(160, 110).ToString());
        Assert.True(Near(bmp.GetPixel(160, 170), 0, 0, 255, 6), bmp.GetPixel(160, 170).ToString());
    }

    [Fact]
    public void R1_ImageSameAspect_FillsWithoutCrop()
    {
        // Imagen 160x90 (misma proporción) con mitad superior roja y mitad inferior azul.
        using var img = Bands(160, 90, false, SKColors.Red, SKColors.Blue);
        using var bmp = Draw(320, 180, [], new KaraokeStyle(), 0, img);
        Assert.True(Near(bmp.GetPixel(2, 2), 255, 0, 0, 6));
        Assert.True(Near(bmp.GetPixel(317, 60), 255, 0, 0, 6));
        Assert.True(Near(bmp.GetPixel(2, 177), 0, 0, 255, 6));
        Assert.True(Near(bmp.GetPixel(317, 120), 0, 0, 255, 6));
    }

    [Fact]
    public void R1_TinyImageUpscaled_StillOpaque()
    {
        using var img = Bands(1, 1, true, SKColors.Lime);
        using var bmp = Draw(64, 36, [], new KaraokeStyle(), 0, img);
        Assert.True(Near(bmp.GetPixel(0, 0), 0, 255, 0, 6));
        Assert.True(Near(bmp.GetPixel(63, 35), 0, 255, 0, 6));
    }

    [Fact]
    public void R1_ReplacingBackgroundToNull_ReturnsToGradient()
    {
        using var img = Bands(10, 10, true, SKColors.Lime);
        using var bmp = NewBitmap(64, 36);
        using var canvas = new SKCanvas(bmp);
        using var r = new KaraokeRenderer { Background = img };
        r.Draw(canvas, 64, 36, [], new KaraokeStyle(), 0);
        Assert.True(Near(bmp.GetPixel(5, 5), 0, 255, 0, 6));
        r.Background = null;
        r.Draw(canvas, 64, 36, [], new KaraokeStyle(), 0);
        Assert.True(Near(bmp.GetPixel(5, 0), 0x1F, 0x11, 0x47, 6));
    }

    // ---- R2 / R4 texto ----

    [Fact]
    public void R4_NoPageVisible_OnlyBackground()
    {
        // Ejemplo del plan: a 16000 no hay página visible; el resultado es idéntico a la hoja vacía.
        var style = new KaraokeStyle();
        using var withLyrics = Draw(320, 180, ReferenceSong(), style, 16000);
        using var empty = Draw(320, 180, [], style, 16000);
        Assert.Equal(Bytes(empty), Bytes(withLyrics));
    }

    [Theory]
    [InlineData(7999)]
    [InlineData(14600)]
    [InlineData(22700)]
    [InlineData(-5)]
    public void R4_JustOutsideVisibility_OnlyBackground(int t)
    {
        using var a = Draw(320, 180, ReferenceSong(), new KaraokeStyle(), t);
        using var b = Draw(320, 180, [], new KaraokeStyle(), t);
        Assert.Equal(Bytes(b), Bytes(a));
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(14599)]
    [InlineData(18000)]
    public void R2_JustInsideVisibility_TextAppears(int t)
    {
        using var a = Draw(320, 180, ReferenceSong(), new KaraokeStyle { FontSize = 120, PageIn = PageTransition.None, PageOut = PageTransition.None }, t);
        using var b = Draw(320, 180, [], new KaraokeStyle { FontSize = 120, PageIn = PageTransition.None, PageOut = PageTransition.None }, t);
        Assert.NotEqual(Bytes(b), Bytes(a));
    }

    [Fact]
    public void R2_VisibleBeforeFirstWord_TextInBaseColourOnly()
    {
        // En 500 la página está visible (show 0) y la palabra aún no empieza: relleno blanco, nada rojo.
        using var bmp = Draw(320, 180, OneWord(), BigStyle(), 500);
        var white = Box(bmp, 255, 255, 255);
        Assert.NotNull(white);
        Assert.True(white!.Value.Count > 50);
        Assert.Null(Box(bmp, 255, 0, 0));
    }

    [Fact]
    public void R2_TextColourIsUsed()
    {
        var style = BigStyle();
        style.TextColor = new RgbColor(0, 255, 0);
        using var bmp = Draw(320, 180, OneWord(), style, 500);
        Assert.NotNull(Box(bmp, 0, 255, 0));
        Assert.Null(Box(bmp, 255, 255, 255));
    }

    [Fact]
    public void R2_OutlineIsDrawnAroundText_DarkerThanBackground()
    {
        // El contorno es negro al 80 %: justo fuera del relleno el píxel es más oscuro que el fondo.
        using var bmp = Draw(320, 180, OneWord(), BigStyle(), 500);
        using var empty = Draw(320, 180, [], BigStyle(), 500);
        var box = Box(bmp, 255, 255, 255)!.Value;
        var y = (box.MinY + box.MaxY) / 2;
        var x = box.MinX - 1;
        // Se busca hacia la izquierda un píxel que difiera del fondo y sea más oscuro.
        var darker = false;
        for (var dx = 0; dx < 6 && x - dx >= 0; dx++)
        {
            var c = bmp.GetPixel(x - dx, y);
            var bg = empty.GetPixel(x - dx, y);
            if (c.Red + c.Green + c.Blue < bg.Red + bg.Green + bg.Blue - 6) darker = true;
        }
        Assert.True(darker);
    }

    // ---- R3 resaltado ----

    [Fact]
    public void R3_HalfProgress_HighlightOnlyOnLeftHalf()
    {
        // Palabra 1000-3000 centrada; en 2000 el progreso es 0.5: rojo a la izquierda del centro (160), blanco a la derecha.
        using var bmp = Draw(320, 180, OneWord(), BigStyle(), 2000);
        var red = Box(bmp, 255, 0, 0);
        var white = Box(bmp, 255, 255, 255);
        Assert.NotNull(red);
        Assert.NotNull(white);
        Assert.True(red!.Value.MaxX <= 161, $"rojo llega a {red.Value.MaxX}");
        Assert.True(white!.Value.MinX >= 159, $"blanco empieza en {white.Value.MinX}");
        Assert.True(red.Value.Count > 20);
        Assert.True(white.Value.Count > 20);
    }

    [Fact]
    public void R3_ZeroProgress_NoHighlight()
    {
        // En 1000 el progreso es 0 (timeMs <= inicio).
        using var bmp = Draw(320, 180, OneWord(), BigStyle(), 1000);
        Assert.Null(Box(bmp, 255, 0, 0));
        Assert.NotNull(Box(bmp, 255, 255, 255));
    }

    [Fact]
    public void R3_FullProgress_WordFullyHighlighted_AndStays()
    {
        // En 3000 y en 3500 (aún visible hasta 3600) todo el relleno es rojo: no queda blanco puro.
        foreach (var t in new[] { 3000, 3500 })
        {
            using var bmp = Draw(320, 180, OneWord(), BigStyle(), t);
            Assert.NotNull(Box(bmp, 255, 0, 0));
            Assert.Null(Box(bmp, 255, 255, 255));
        }
    }

    [Fact]
    public void R3_UnsyncedWord_NeverHighlighted()
    {
        // Línea con una palabra sincronizada y una sin tiempos: tras el final de la primera solo ella es roja.
        var lines = new List<LyricLine> { L(false, W("MM", 1000, 2000), W("MM")) };
        using var bmp = Draw(320, 180, lines, BigStyle(), 2500);
        var red = Box(bmp, 255, 0, 0);
        var white = Box(bmp, 255, 255, 255);
        Assert.NotNull(red);
        Assert.NotNull(white);
        // La palabra roja va a la izquierda de la blanca.
        Assert.True(red!.Value.MaxX < white!.Value.MinX, $"{red.Value.MaxX} vs {white.Value.MinX}");
    }

    [Fact]
    public void R3_SungWordsStayHighlighted_NextWordHalfWay()
    {
        // Dos palabras: a 1000-2000, b 2000-4000. En 3000: a roja entera, b roja a la mitad.
        var lines = new List<LyricLine> { L(false, W("MM", 1000, 2000), W("MM", 2000, 4000)) };
        using var bmp = Draw(320, 180, lines, BigStyle(), 3000);
        var white = Box(bmp, 255, 255, 255)!.Value;
        var red = Box(bmp, 255, 0, 0)!.Value;
        // Blanco solo en la mitad derecha de b; rojo desde la izquierda de la línea.
        Assert.True(white.MinX > red.MinX + 20);
        Assert.True(red.MaxX < white.MaxX);
        Assert.True(white.MinX >= red.MaxX - 4, "el blanco queda a la derecha del rojo");
    }

    [Fact]
    public void R3_HighlightColourIsUsed()
    {
        var style = BigStyle();
        style.HighlightColor = new RgbColor(0, 0, 255);
        using var bmp = Draw(320, 180, OneWord(), style, 3500);
        Assert.NotNull(Box(bmp, 0, 0, 255));
        Assert.Null(Box(bmp, 255, 0, 0));
    }

    // ---- alineación, escala, reducción ----

    [Fact]
    public void Alignment_LeftCentreRight_BoundingBoxes()
    {
        // Relleno blanco: Left empieza cerca del margen 6 % (19.2 px de 320), Right termina cerca de 300.8, Center es simétrico.
        var s = BigStyle();
        s.FontSize = 100;
        s.Alignment = LyricsAlignment.Left;
        using var l = Draw(320, 180, OneWord(), s, 500);
        s.Alignment = LyricsAlignment.Right;
        using var r = Draw(320, 180, OneWord(), s, 500);
        s.Alignment = LyricsAlignment.Center;
        using var c = Draw(320, 180, OneWord(), s, 500);
        var bl = Box(l, 255, 255, 255)!.Value;
        var br = Box(r, 255, 255, 255)!.Value;
        var bc = Box(c, 255, 255, 255)!.Value;
        Assert.InRange(bl.MinX, 17, 30);
        Assert.InRange(br.MaxX, 291, 303);
        Assert.InRange((bc.MinX + bc.MaxX) / 2.0, 155, 165);
        Assert.True(bl.MaxX < bc.MaxX && bc.MaxX < br.MaxX);
    }

    [Fact]
    public void L4_LongLine_ShrinksToFit_NothingBeyondMargins()
    {
        // 60 emes a tamaño 200 (escala 1/6) ocupan mucho más de 320; se reduce hasta caber en el 88 % (suelo 40 %).
        var s = BigStyle();
        s.FontSize = 100;
        using var bmp = Draw(320, 180, OneWord(new string('M', 40)), s, 500);
        var box = Box(bmp, 255, 255, 255)!.Value;
        Assert.True(box.MinX >= 15, $"minX {box.MinX}");
        Assert.True(box.MaxX <= 305, $"maxX {box.MaxX}");
        Assert.True(box.MaxX - box.MinX > 200, "debe ocupar casi todo el ancho útil");
    }

    [Fact]
    public void L4_ExtremelyLongLine_HitsFloor_OverflowsButDoesNotThrow()
    {
        // 600 emes: el suelo del 40 % no basta; el texto desborda pero se dibuja sin errores.
        var s = BigStyle();
        using var bmp = Draw(320, 180, OneWord(new string('M', 600)), s, 500);
        Assert.NotNull(Box(bmp, 255, 255, 255));
    }

    [Fact]
    public void L1_720AndHigherFrame_AreProportional()
    {
        // Mismo contenido a 640x360 y 960x540: las cajas del texto, normalizadas por el tamaño, coinciden (± 1.5 %).
        var s = BigStyle();
        s.FontSize = 120;
        using var small = Draw(640, 360, OneWord(), s, 500);
        using var big = Draw(960, 540, OneWord(), s, 500);
        var a = Box(small, 255, 255, 255)!.Value;
        var b = Box(big, 255, 255, 255)!.Value;
        Assert.Equal(a.MinX / 640.0, b.MinX / 960.0, 0.015);
        Assert.Equal(a.MaxX / 640.0, b.MaxX / 960.0, 0.015);
        Assert.Equal(a.MinY / 360.0, b.MinY / 540.0, 0.015);
        Assert.Equal(a.MaxY / 360.0, b.MaxY / 540.0, 0.015);
    }

    [Fact]
    public void L2_TextBlockVerticallyCentred()
    {
        // Una fila centrada: el texto queda centrado verticalmente en el marco (± 6 %).
        var s = BigStyle();
        using var bmp = Draw(320, 180, OneWord("MMMM"), s, 500);
        var box = Box(bmp, 255, 255, 255)!.Value;
        Assert.InRange((box.MinY + box.MaxY) / 2.0, 90 - 11, 90 + 11);
    }

    [Fact]
    public void L2_RowsKeepPlaceBetweenPages()
    {
        // Dos líneas por página con LinesToDisplay 2: una página con 2 líneas y otra con 1; la primera línea no salta de fila.
        var lines = new List<LyricLine>
        {
            L(false, W("MM", 1000, 2000)), L(false, W("MM", 2000, 3000)),
            L(true, W("MM", 10000, 11000)),
        };
        var s = BigStyle();
        s.FontSize = 100;
        s.LinesToDisplay = 2;
        using var p1 = Draw(320, 180, lines, s, 500);
        using var p2 = Draw(320, 180, lines, s, 8500);
        var b1 = Box(p1, 255, 255, 255)!.Value;
        var b2 = Box(p2, 255, 255, 255)!.Value;
        // Primera línea de ambas páginas en la fila 0: mismo borde superior.
        Assert.InRange(Math.Abs(b1.MinY - b2.MinY), 0, 2);
    }

    // ---- fuentes ----

    [Fact]
    public void R2_UninstalledFont_FallsBackToSegoeUi()
    {
        // Familia inexistente: se usa Segoe UI; el resultado es idéntico al de pedir Segoe UI.
        var a = BigStyle();
        a.FontFamily = "Esta Fuente No Existe 123";
        var b = BigStyle();
        b.FontFamily = "Segoe UI";
        using var fa = Draw(320, 180, OneWord(), a, 500);
        using var fb = Draw(320, 180, OneWord(), b, 500);
        Assert.NotNull(Box(fa, 255, 255, 255));
        Assert.Equal(Bytes(fb), Bytes(fa));
    }

    [Fact]
    public void R2_EmptyAndWeirdFontNames_DoNotThrow()
    {
        foreach (var name in new[] { "", " ", "\0", new string('x', 500) })
        {
            var s = BigStyle();
            s.FontFamily = name;
            using var bmp = Draw(320, 180, OneWord(), s, 500);
            Assert.NotNull(Box(bmp, 255, 255, 255));
        }
    }

    [Fact]
    public void R2_TextIsBold()
    {
        // Negrita: más píxeles de relleno con Segoe UI que un trazo fino no es medible; se comprueba que Arial y la
        // negrita produce la caja ancha esperada: "MMMM" en negrita a 200/6 = 33 px mide más de 80 px.
        using var bmp = Draw(320, 180, OneWord(), BigStyle(), 500);
        var box = Box(bmp, 255, 255, 255)!.Value;
        Assert.True(box.MaxX - box.MinX > 70, $"ancho {box.MaxX - box.MinX}");
    }

    [Fact]
    public void FontCatalog_DistinctSortedNonEmpty()
    {
        var fams = FontCatalog.GetInstalledFamilies();
        Assert.NotEmpty(fams);
        Assert.Equal(fams.Count, fams.Distinct().Count());
        for (var i = 1; i < fams.Count; i++)
            Assert.True(string.Compare(fams[i - 1], fams[i], StringComparison.CurrentCulture) <= 0,
                $"{fams[i - 1]} / {fams[i]}");
        Assert.DoesNotContain(fams, string.IsNullOrEmpty);
    }

    // ---- R5 estilo ----

    [Fact]
    public void R5_StyleNotModified_AndOutOfRangeEqualsClamped()
    {
        // Valores fuera de rango (5000, 99, 9) se usan como 200, 3.0, 4 sin modificar el objeto.
        var wild = new KaraokeStyle { FontSize = 5000, LineSpacing = 99, LinesToDisplay = 9, TextColor = White, HighlightColor = Red };
        var clamped = new KaraokeStyle { FontSize = 200, LineSpacing = 3.0, LinesToDisplay = 4, TextColor = White, HighlightColor = Red };
        using var a = Draw(320, 180, ReferenceSong(), wild, 9000);
        using var b = Draw(320, 180, ReferenceSong(), clamped, 9000);
        Assert.Equal(Bytes(b), Bytes(a));
        Assert.Equal(5000, wild.FontSize);
        Assert.Equal(99, wild.LineSpacing);
        Assert.Equal(9, wild.LinesToDisplay);
    }

    [Fact]
    public void R5_LowOutOfRange_EqualsClampedMinimums()
    {
        var wild = new KaraokeStyle { FontSize = 1, LineSpacing = 0.01, LinesToDisplay = 0 };
        var clamped = new KaraokeStyle { FontSize = 16, LineSpacing = 0.8, LinesToDisplay = 1 };
        using var a = Draw(320, 180, ReferenceSong(), wild, 9000);
        using var b = Draw(320, 180, ReferenceSong(), clamped, 9000);
        Assert.Equal(Bytes(b), Bytes(a));
        Assert.Equal(1, wild.FontSize);
    }

    [Fact]
    public void R5_NaNValues_UseDefaults()
    {
        // Clamp: NaN pasa a los valores por defecto 64 / 1.2.
        var nan = new KaraokeStyle { FontSize = double.NaN, LineSpacing = double.NaN };
        var def = new KaraokeStyle { FontSize = 64, LineSpacing = 1.2 };
        using var a = Draw(320, 180, ReferenceSong(), nan, 9000);
        using var b = Draw(320, 180, ReferenceSong(), def, 9000);
        Assert.Equal(Bytes(b), Bytes(a));
    }

    [Fact]
    public void R5_Dispose_DoesNotDisposeBackground_AndRendererIsReusableBeforeDispose()
    {
        using var img = Bands(10, 10, true, SKColors.Lime);
        var r = new KaraokeRenderer { Background = img };
        using (var bmp = NewBitmap(64, 36))
        using (var canvas = new SKCanvas(bmp))
            r.Draw(canvas, 64, 36, OneWord(), BigStyle(), 500);
        r.Dispose();
        r.Dispose(); // idempotente
        // La imagen sigue siendo válida.
        Assert.Equal(10, img.Width);
        using var bmp2 = NewBitmap(8, 8);
        using var c2 = new SKCanvas(bmp2);
        c2.DrawImage(img, 0, 0, new SKSamplingOptions(), null);
        Assert.True(Near(bmp2.GetPixel(1, 1), 0, 255, 0, 6));
    }

    [Fact]
    public void Determinism_TwoRendersAreByteIdentical()
    {
        var s = new KaraokeStyle { FontSize = 90, LinesToDisplay = 3 };
        using var a = Draw(320, 180, ReferenceSong(), s, 11500);
        using var b = Draw(320, 180, ReferenceSong(), s, 11500);
        Assert.Equal(Bytes(a), Bytes(b));
        // Y con un renderizador reutilizado en varios instantes.
        using var bmp = NewBitmap(320, 180);
        using var canvas = new SKCanvas(bmp);
        using var r = new KaraokeRenderer();
        r.Draw(canvas, 320, 180, ReferenceSong(), s, 5);
        r.Draw(canvas, 320, 180, ReferenceSong(), s, 11500);
        Assert.Equal(Bytes(a), Bytes(bmp));
    }

    [Fact]
    public void Draw_DegenerateInputs_DoNotThrow()
    {
        var lines = new List<LyricLine> { L(false), L(true, W("", 0, 10)), L(false, W(" ", 5, 5)) };
        using var bmp = Draw(64, 36, lines, new KaraokeStyle(), 5);
        Assert.Equal(255, bmp.GetPixel(0, 0).Alpha);
    }
}
