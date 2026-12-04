using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>
/// Dibuja el cuadro del karaoke para un instante. Lo usan la vista previa y la exportación, de modo que lo que
/// se ve es lo que se exporta. Es determinista: mismas entradas, mismos píxeles.
/// </summary>
public sealed class KaraokeRenderer : IDisposable
{
    /// <summary>Alto de referencia, en píxeles, para el que están pensadas las medidas del estilo.</summary>
    public const int ReferenceHeight = 1080;

    private const string FallbackFamily = "Segoe UI";

    private static readonly SKColor GradientTop = new(0x1F, 0x11, 0x47);
    private static readonly SKColor GradientBottom = new(0x0A, 0x25, 0x40);

    private readonly Dictionary<string, SKTypeface> _typefaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FontFallbackSet> _fallbacks = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<string> _languageHints = [];

    /// <summary>
    /// Qué se dibuja detrás de la letra; lo posee quien lo asigna. <c>null</c> dibuja el degradado, que también
    /// se dibuja mientras la fuente no tiene nada que mostrar.
    /// </summary>
    public IBackgroundSource? BackgroundSource { get; set; }

    /// <summary>
    /// Atajo para una sola imagen: la envuelve en una fuente que no la libera. La posee quien la asigna;
    /// <c>null</c> dibuja el fondo predeterminado.
    /// </summary>
    public SKImage? Background
    {
        get => (BackgroundSource as ImageBackgroundSource)?.Image;
        set => BackgroundSource = value is null ? null : new ImageBackgroundSource(value);
    }

    /// <summary>
    /// Volumen del audio, de 0 a 1, en un instante. Con el estilo en fondo reactivo, el fondo (nunca la letra) late
    /// con él; sin función no se mueve.
    /// </summary>
    public Func<int, float>? AudioLevel { get; set; }

    /// <summary>
    /// Idiomas del proyecto que orientan la elección de la tipografía de reserva (variante regional de los
    /// ideogramas). Cambiar su contenido descarta lo resuelto hasta ahora; asignar una secuencia igual no hace nada.
    /// </summary>
    public IReadOnlyList<string> LanguageHints
    {
        get => _languageHints;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_languageHints.SequenceEqual(value, StringComparer.Ordinal))
                return;

            _languageHints = [.. value];
            DisposeFallbacks();
        }
    }

    /// <summary>
    /// Pinta todo el cuadro (fondo opaco) y, si hay una página visible en <paramref name="timeMs"/>, su letra con el
    /// resaltado de lo ya cantado. Los valores numéricos del estilo se usan limitados sin modificar el objeto.
    /// </summary>
    public void Draw(SKCanvas canvas, int width, int height, IReadOnlyList<LyricLine> lines, KaraokeStyle style, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(style);

        DrawBackground(canvas, width, height, style, timeMs);

        // Las páginas se recalculan en cada cuadro: dependen de los tiempos de la letra, que se editan, y el coste es lineal.
        var pages = LyricPager.BuildPages(lines, StyleLimits.ClampLinesToDisplay(style.LinesToDisplay));
        DrawLyrics(canvas, width, height, lines, style, pages, timeMs);
    }

    /// <summary>
    /// Como el otro <c>Draw</c> pero con todo el proyecto: además de la letra dibuja la tarjeta de título al inicio y
    /// toma los idiomas del proyecto para elegir las tipografías de reserva.
    /// </summary>
    public void Draw(SKCanvas canvas, int width, int height, KaraokeProject project, int timeMs)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(project);

        LanguageHints = project.Languages;
        var style = project.Style;
        DrawBackground(canvas, width, height, style, timeMs);

        var pages = LyricPager.BuildPages(project.Lines, StyleLimits.ClampLinesToDisplay(style.LinesToDisplay));
        if (TitleCardTiming.EndMs(project.TitleCard, project.Metadata.Title, pages) is { } end && timeMs >= 0 && timeMs < end)
        {
            DrawTitleCard(canvas, width, height, project, TitleCardTiming.Opacity(timeMs, end));
            return;
        }

        DrawLyrics(canvas, width, height, project.Lines, style, pages, timeMs);
    }

    /// <summary>Libera las tipografías en caché. No libera la fuente de fondo.</summary>
    public void Dispose()
    {
        DisposeFallbacks();
        foreach (var typeface in _typefaces.Values)
            typeface.Dispose();
        _typefaces.Clear();
    }

    private void DrawLyrics(
        SKCanvas canvas, int width, int height, IReadOnlyList<LyricLine> lines, KaraokeStyle style, IReadOnlyList<LyricPage> pages, int timeMs)
    {
        var page = LyricPager.FindVisible(pages, timeMs);
        if (page is null)
            return;

        var set = GetFallback(style);
        var layout = FrameLayout.Compute(page, lines, style, width, height, MeasureFor(set, style));
        var transition = PageTransitions.At(style.PageIn, style.PageOut, style.TransitionMs, page.ShowMs, page.HideMs, timeMs);
        if (transition.IsIdentity)
        {
            DrawPage(canvas, set, layout, lines, style, timeMs);
            return;
        }

        // Sombra, contorno, relleno, resaltado y barras comparten la misma capa y la misma transformación, de modo que
        // ninguna parte de la página se adelanta ni se queda atrás.
        var saved = canvas.Save();
        var last = layout.Lines[^1];
        var centerY = (layout.Lines[0].RowTop + last.RowTop + last.RowHeight) / 2f;
        var centerX = (layout.Lines.Min(line => line.Words[0].X) + layout.Lines.Max(line => line.Words[^1].X + line.Words[^1].Width)) / 2f;
        canvas.Translate(0, (float)(transition.OffsetRows * layout.Lines[0].RowHeight));
        if (transition.Scale != 1)
        {
            canvas.Translate(centerX, centerY);
            canvas.Scale((float)transition.Scale);
            canvas.Translate(-centerX, -centerY);
        }

        if (transition.Opacity < 1)
        {
            using var fade = new SKPaint { Color = new SKColor(0, 0, 0, (byte)Math.Round(Math.Clamp(transition.Opacity, 0, 1) * 255)) };
            canvas.SaveLayer(fade);
        }

        DrawPage(canvas, set, layout, lines, style, timeMs);
        canvas.RestoreToCount(saved);
    }

    private static void DrawPage(
        SKCanvas canvas, FontFallbackSet set, FrameLayout layout, IReadOnlyList<LyricLine> lines, KaraokeStyle style, int timeMs)
    {
        var metrics = set.GetFont(0, layout.FontSize).Metrics;
        var spacing = TextLook.LetterSpacing(style, layout.FontSize);

        using var outline = NewOutline(style, layout.FontSize);
        using var fill = new SKPaint { IsAntialias = true, Color = ToSkia(style.TextColor) };
        using var highlight = new SKPaint { IsAntialias = true, Color = ToSkia(style.HighlightColor) };

        float Baseline(PlacedLine placed) => placed.RowTop + placed.RowHeight / 2f - (metrics.Ascent + metrics.Descent) / 2f;

        // Estado de cada palabra en este instante, en el orden del diseño.
        var states = layout.Lines
            .Select(placed => placed.Words.Select(word =>
            {
                var source = lines[word.Word.Line].Words[word.Word.Word];
                return WordEffects.At(source.Effect ?? style.WordEffect, source.StartMs, source.EndMs, timeMs);
            }).ToArray())
            .ToArray();

        // La barra del subrayado crece justo debajo del descenso de la fuente.
        var barHeight = (float)(layout.FontSize * WordEffects.BarThickness);
        SKRect Bar(PlacedLine placed, PlacedWord word, WordEffectState state) =>
            SKRect.Create(word.X, Baseline(placed) + metrics.Descent, (float)(word.Width * state.Bar), barHeight);

        // Una palabra que salta se dibuja entera al final y escalada sobre su centro: sus vecinas no se mueven.
        void Lifted(PlacedLine placed, PlacedWord word, WordEffectState state, Action draw)
        {
            canvas.Save();
            var cx = word.X + word.Width / 2f;
            var cy = placed.RowTop + placed.RowHeight / 2f;
            canvas.Translate(cx, cy);
            canvas.Scale((float)state.Scale);
            canvas.Translate(-cx, -cy);
            draw();
            canvas.Restore();
        }

        DrawShadow(canvas, style, layout.FontSize, (stroke, shadowFill) =>
        {
            for (var l = 0; l < layout.Lines.Count; l++)
            {
                var placed = layout.Lines[l];
                var baseline = Baseline(placed);
                for (var w = 0; w < placed.Words.Count; w++)
                {
                    var word = placed.Words[w];
                    var state = states[l][w];

                    void Silhouette()
                    {
                        if (stroke.StrokeWidth > 0)
                            DrawRuns(canvas, set, word.Text, word.X, baseline, layout.FontSize, stroke, drawColor: false, spacing);
                        DrawRuns(canvas, set, word.Text, word.X, baseline, layout.FontSize, shadowFill, drawColor: true, spacing);
                    }

                    if (state.Scale != 1)
                        Lifted(placed, word, state, Silhouette);
                    else
                        Silhouette();

                    if (state.Bar > 0)
                    {
                        var bar = Bar(placed, word, state);
                        if (stroke.StrokeWidth > 0)
                            canvas.DrawRect(bar, stroke);
                        canvas.DrawRect(bar, shadowFill);
                    }
                }
            }
        });

        for (var l = 0; l < layout.Lines.Count; l++)
        {
            var placed = layout.Lines[l];
            var baseline = Baseline(placed);
            var rowStates = states[l];

            if (outline.StrokeWidth > 0)
            {
                for (var w = 0; w < placed.Words.Count; w++)
                {
                    var word = placed.Words[w];
                    if (rowStates[w].Scale == 1)
                        DrawRuns(canvas, set, word.Text, word.X, baseline, layout.FontSize, outline, drawColor: false, spacing);
                    if (rowStates[w].Bar > 0)
                        canvas.DrawRect(Bar(placed, word, rowStates[w]), outline);
                }
            }

            for (var w = 0; w < placed.Words.Count; w++)
            {
                if (rowStates[w].Scale == 1)
                    DrawRuns(canvas, set, placed.Words[w].Text, placed.Words[w].X, baseline, layout.FontSize, fill, drawColor: true, spacing);
            }

            for (var w = 0; w < placed.Words.Count; w++)
            {
                if (rowStates[w].Scale == 1)
                    DrawHighlight(canvas, set, placed, placed.Words[w], rowStates[w], baseline, layout.FontSize, highlight, spacing);
                if (rowStates[w].Bar > 0)
                    canvas.DrawRect(Bar(placed, placed.Words[w], rowStates[w]), highlight);
            }
        }

        for (var l = 0; l < layout.Lines.Count; l++)
        {
            var placed = layout.Lines[l];
            var baseline = Baseline(placed);
            for (var w = 0; w < placed.Words.Count; w++)
            {
                var word = placed.Words[w];
                var state = states[l][w];
                if (state.Scale == 1)
                    continue;

                Lifted(placed, word, state, () =>
                {
                    if (outline.StrokeWidth > 0)
                        DrawRuns(canvas, set, word.Text, word.X, baseline, layout.FontSize, outline, drawColor: false, spacing);
                    DrawRuns(canvas, set, word.Text, word.X, baseline, layout.FontSize, fill, drawColor: true, spacing);
                    DrawHighlight(canvas, set, placed, word, state, baseline, layout.FontSize, highlight, spacing);
                });
            }
        }
    }

    // El resaltado entero con la opacidad del efecto, o recortado a la fracción ya cantada (el barrido de siempre).
    private static void DrawHighlight(
        SKCanvas canvas, FontFallbackSet set, PlacedLine placed, PlacedWord word, WordEffectState state, float baseline,
        float size, SKPaint highlight, float spacing)
    {
        if (state.Fill <= 0 || state.FillOpacity <= 0)
            return;

        if (state.Fill >= 1)
        {
            if (state.FillOpacity >= 1)
            {
                DrawRuns(canvas, set, word.Text, word.X, baseline, size, highlight, drawColor: false, spacing);
                return;
            }

            using var blended = new SKPaint { IsAntialias = true, Color = highlight.Color.WithAlpha((byte)Math.Round(state.FillOpacity * 255)) };
            DrawRuns(canvas, set, word.Text, word.X, baseline, size, blended, drawColor: false, spacing);
            return;
        }

        canvas.Save();
        canvas.ClipRect(new SKRect(word.X, placed.RowTop, word.X + (float)(word.Width * state.Fill), placed.RowTop + placed.RowHeight), SKClipOperation.Intersect, true);
        DrawRuns(canvas, set, word.Text, word.X, baseline, size, highlight, drawColor: false, spacing);
        canvas.Restore();
    }
    // Título, artista y álbum centrados, con la fuente, los colores, el contorno y la sombra de la letra y sin resaltado.
    private void DrawTitleCard(SKCanvas canvas, int width, int height, KaraokeProject project, double opacity)
    {
        var style = project.Style;
        var card = project.TitleCard;
        var entries = new List<(string Text, double Scale)>
        {
            (TextLook.Display(style, project.Metadata.Title.Trim()), TitleCardLayout.TitleScale),
        };
        if (card.ShowArtist && !string.IsNullOrWhiteSpace(project.Metadata.Artist))
            entries.Add((TextLook.Display(style, project.Metadata.Artist.Trim()), TitleCardLayout.ArtistScale));
        if (card.ShowAlbum && !string.IsNullOrWhiteSpace(project.Metadata.Album))
            entries.Add((TextLook.Display(style, project.Metadata.Album.Trim()), TitleCardLayout.AlbumScale));

        var set = GetFallback(style);
        var lines = TitleCardLayout.Compute(entries, style, width, height, MeasureFor(set, style));

        // Todo el bloque pasa por una capa para que la aparición y la desaparición afecten por igual a sombra, contorno y relleno.
        using var fade = new SKPaint { Color = new SKColor(0, 0, 0, (byte)Math.Round(opacity * 255)) };
        canvas.SaveLayer(fade);

        using var fill = new SKPaint { IsAntialias = true, Color = ToSkia(style.TextColor) };
        foreach (var line in lines)
        {
            var metrics = set.GetFont(0, line.FontSize).Metrics;
            var baseline = line.RowTop + line.RowHeight / 2f - (metrics.Ascent + metrics.Descent) / 2f;
            var spacing = TextLook.LetterSpacing(style, line.FontSize);

            DrawShadow(canvas, style, line.FontSize, (stroke, shadowFill) =>
            {
                if (stroke.StrokeWidth > 0)
                    DrawRuns(canvas, set, line.Text, line.X, baseline, line.FontSize, stroke, drawColor: false, spacing);
                DrawRuns(canvas, set, line.Text, line.X, baseline, line.FontSize, shadowFill, drawColor: true, spacing);
            });
            using var outline = NewOutline(style, line.FontSize);
            if (outline.StrokeWidth > 0)
                DrawRuns(canvas, set, line.Text, line.X, baseline, line.FontSize, outline, drawColor: false, spacing);
            DrawRuns(canvas, set, line.Text, line.X, baseline, line.FontSize, fill, drawColor: true, spacing);
        }

        canvas.Restore();
    }

    // Un emoji se dibuja una vez, con sus propios colores: Skia ignora el color y el trazo del pincel en esos glifos,
    // así que no lleva contorno ni cambia con el resaltado. Con espacio extra entre letras se dibuja grupo a grupo,
    // sumando lo mismo que FontFallbackSet.MeasureSpaced; sin él se conserva el camino de siempre, tramo a tramo.
    private static void DrawRuns(
        SKCanvas canvas, FontFallbackSet set, string text, float x, float baseline, float size, SKPaint paint, bool drawColor, float spacing)
    {
        if (spacing == 0f)
        {
            foreach (var run in set.Runs(text))
            {
                var font = set.GetFont(run.Face, size);
                if (!run.IsColor || drawColor)
                    canvas.DrawText(run.Text, x, baseline, SKTextAlign.Left, font, paint);
                x += font.MeasureText(run.Text);
            }

            return;
        }

        var clusters = set.Clusters(text);
        for (var i = 0; i < clusters.Count; i++)
        {
            var font = set.GetFont(clusters[i].Face, size);
            if (!clusters[i].IsColor || drawColor)
                canvas.DrawText(clusters[i].Text, x, baseline, SKTextAlign.Left, font, paint);
            x += font.MeasureText(clusters[i].Text);
            if (i < clusters.Count - 1)
                x += spacing;
        }
    }

    // La sombra es la silueta de todo lo dibujado (contorno, relleno y emojis) en el color de la sombra, desplazada y
    // desenfocada. Se compone desde una capa para que contorno y relleno no sumen opacidad donde se solapan.
    private static void DrawShadow(SKCanvas canvas, KaraokeStyle style, float size, Action<SKPaint, SKPaint> draw)
    {
        var offset = TextLook.ShadowOffset(style, size);
        if (offset <= 0)
            return;

        var sigma = TextLook.ShadowSigma(style, size);
        using var layer = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateBlendMode(TextLook.ShadowColor(style), SKBlendMode.SrcIn),
            ImageFilter = sigma > 0 ? SKImageFilter.CreateBlur(sigma, sigma) : null,
        };
        using var stroke = NewOutline(style, size);
        stroke.Color = SKColors.White;
        using var fill = new SKPaint { IsAntialias = true, Color = SKColors.White };

        canvas.SaveLayer(layer);
        canvas.Translate(offset, offset);
        draw(stroke, fill);
        canvas.Restore();
    }

    private static SKPaint NewOutline(KaraokeStyle style, float size) => new()
    {
        IsAntialias = true,
        IsStroke = true,
        StrokeJoin = SKStrokeJoin.Round,
        StrokeWidth = TextLook.OutlineWidth(style, size),
        Color = TextLook.OutlineColor(style),
    };

    private static Func<string, float, float> MeasureFor(FontFallbackSet set, KaraokeStyle style) =>
        StyleLimits.ClampLetterSpacing(style.LetterSpacing) == 0
            ? set.Measure
            : (text, size) => set.MeasureSpaced(text, size, TextLook.LetterSpacing(style, size));

    private void DisposeFallbacks()
    {
        foreach (var set in _fallbacks.Values)
            set.Dispose();
        _fallbacks.Clear();
    }

    private FontFallbackSet GetFallback(KaraokeStyle style)
    {
        var family = string.IsNullOrWhiteSpace(style.FontFamily) ? FallbackFamily : style.FontFamily;
        var key = $"{family}|{(style.Bold ? 'b' : 'n')}{(style.Italic ? 'i' : 'u')}";
        if (_fallbacks.TryGetValue(key, out var cached))
            return cached;

        var fontStyle = FontStyleOf(style);
        var set = new FontFallbackSet(GetTypeface(family, fontStyle, key), fontStyle, FontHints.For(_languageHints));
        _fallbacks[key] = set;
        return set;
    }

    private static SKFontStyle FontStyleOf(KaraokeStyle style) => (style.Bold, style.Italic) switch
    {
        (true, true) => SKFontStyle.BoldItalic,
        (true, false) => SKFontStyle.Bold,
        (false, true) => SKFontStyle.Italic,
        _ => SKFontStyle.Normal,
    };

    private static SKColor ToSkia(RgbColor color) => new(color.R, color.G, color.B);

    private void DrawBackground(SKCanvas canvas, int width, int height, KaraokeStyle style, int timeMs)
    {
        var strength = StyleLimits.ClampReactiveStrength(style.ReactiveStrength) / 100;
        var level = style.BackgroundReactive && AudioLevel is { } audioLevel && strength > 0
            ? Math.Clamp(audioLevel(timeMs), 0f, 1f)
            : 0f;
        var pulse = strength * (float.IsNaN(level) ? 0 : level);

        // El fondo crece sobre el centro del cuadro; la letra se dibuja después, sin esa transformación.
        var saved = canvas.Save();
        if (pulse > 0)
        {
            var scale = (float)(1 + 0.06 * pulse);
            canvas.Translate(width / 2f, height / 2f);
            canvas.Scale(scale);
            canvas.Translate(-width / 2f, -height / 2f);
        }

        DrawSource(canvas, width, height, timeMs);
        canvas.RestoreToCount(saved);

        // Primero se oscurece y después se aclara: así el latido se nota también con el fondo muy oscurecido.
        var dim = StyleLimits.ClampBackgroundDim(style.BackgroundDim);
        if (dim > 0)
            FillOverlay(canvas, width, height, SKColors.Black, dim / 100);

        if (pulse > 0)
            FillOverlay(canvas, width, height, SKColors.White, 0.15 * pulse);
    }

    private void DrawSource(SKCanvas canvas, int width, int height, int timeMs)
    {
        if (BackgroundSource is not null)
        {
            canvas.Clear(SKColors.Black);
            if (BackgroundSource.Draw(canvas, width, height, timeMs))
                return;
        }

        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, 0), new SKPoint(0, height), [GradientTop, GradientBottom], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    private static void FillOverlay(SKCanvas canvas, int width, int height, SKColor color, double opacity)
    {
        using var paint = new SKPaint { Color = color.WithAlpha((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255)) };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    private SKTypeface GetTypeface(string family, SKFontStyle fontStyle, string key)
    {
        if (_typefaces.TryGetValue(key, out var cached))
            return cached;

        var typeface = TryFamily(family, fontStyle) ?? TryFamily(FallbackFamily, fontStyle) ?? SKTypeface.Default;
        _typefaces[key] = typeface;
        return typeface;
    }

    private static SKTypeface? TryFamily(string family, SKFontStyle fontStyle)
    {
        var typeface = SKTypeface.FromFamilyName(family, fontStyle);
        if (typeface is null)
            return null;
        if (string.Equals(typeface.FamilyName, family, StringComparison.OrdinalIgnoreCase))
            return typeface;

        typeface.Dispose();
        return null;
    }
}
