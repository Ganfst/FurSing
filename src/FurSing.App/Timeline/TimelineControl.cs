using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FurSing.Core.Audio;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using SkiaSharp;

namespace FurSing.App.Timeline;

/// <summary>
/// Línea de tiempo: la forma de onda del audio, una barra por palabra sincronizada, una franja por
/// frase y el cursor de reproducción. Arrastrar una barra, uno de sus bordes o una franja ajusta los
/// tiempos; un clic lleva la reproducción a ese punto. Solo pinta el tramo visible.
/// </summary>
/// <remarks>
/// El control modifica directamente las frases que recibe en <see cref="Lines"/> y avisa con
/// <see cref="TimingsEdited"/> al terminar cada ajuste. Las reglas (topes con las palabras vecinas,
/// borde compartido) están en <see cref="TimingEdit"/>; qué se toca, en <see cref="TimelineHitTest"/>.
/// </remarks>
public sealed class TimelineControl : UserControl
{
    private const double DragThresholdPixels = 3;
    private const double ZoomStep = 1.25;
    private const int NudgeMs = 10;
    private const int BigNudgeMs = 50;

    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(
        nameof(Lines), typeof(IReadOnlyList<LyricLine>), typeof(TimelineControl),
        new PropertyMetadata(null, (d, _) => ((TimelineControl)d).OnLinesChanged()));

    public static readonly DependencyProperty TimingVersionProperty = DependencyProperty.Register(
        nameof(TimingVersion), typeof(int), typeof(TimelineControl),
        new PropertyMetadata(0, (d, _) => ((TimelineControl)d).OnTimingsChanged()));

    public static readonly DependencyProperty DurationMsProperty = DependencyProperty.Register(
        nameof(DurationMs), typeof(int), typeof(TimelineControl),
        new PropertyMetadata(0, (d, _) => ((TimelineControl)d).OnDurationChanged()));

    public static readonly DependencyProperty PositionMsProperty = DependencyProperty.Register(
        nameof(PositionMs), typeof(int), typeof(TimelineControl),
        new PropertyMetadata(0, (d, _) => ((TimelineControl)d).OnPositionChanged()));

    public static readonly DependencyProperty WaveformProperty = DependencyProperty.Register(
        nameof(Waveform), typeof(Waveform), typeof(TimelineControl),
        new PropertyMetadata(null, (d, _) => ((TimelineControl)d).Redraw()));

    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(TimelineControl),
        new PropertyMetadata(false, (d, _) => ((TimelineControl)d).OnIsReadOnlyChanged()));

    public static readonly DependencyProperty IsFollowingProperty = DependencyProperty.Register(
        nameof(IsFollowing), typeof(bool), typeof(TimelineControl),
        new PropertyMetadata(false, (d, _) => ((TimelineControl)d)._followSuspended = false));

    private static readonly SKTypeface Typeface = SKTypeface.FromFamilyName("Segoe UI");

    private readonly SKFont _wordFont = new(Typeface, 12.5f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
    private readonly SKFont _rulerFont = new(Typeface, 10.5f) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
    private readonly SkiaCanvas _canvas = new() { UseLayoutRounding = true };
    private readonly ScrollBar _scrollBar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };

    private TimelineDrag? _drag;
    private double _dragStartX;
    private bool _dragMoved;
    private TimelineHit _hover = TimelineHit.Seek;
    private bool _updatingScrollBar;
    private bool _followSuspended;

    public TimelineControl()
    {
        Focusable = true;
        FocusVisualStyle = null;

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_scrollBar, 1);
        grid.Children.Add(_canvas);
        grid.Children.Add(_scrollBar);
        Content = grid;

        _canvas.Draw += OnDraw;
        _canvas.SizeChanged += (_, _) =>
        {
            Viewport.Width = _canvas.ActualWidth;
            UpdateScrollBar();
        };
        _canvas.MouseLeftButtonDown += OnCanvasMouseDown;
        _canvas.MouseMove += (_, e) => PointerMove(e.GetPosition(_canvas));
        _canvas.MouseLeftButtonUp += (_, _) => EndPointer();
        _canvas.LostMouseCapture += (_, _) => PointerUp();
        _canvas.MouseLeave += (_, _) => SetHover(TimelineHit.Seek);
        _scrollBar.ValueChanged += OnScrollBarValueChanged;

        UpdateScrollBar();
    }

    /// <summary>El usuario hizo clic para llevar la reproducción a este instante, en milisegundos.</summary>
    public event EventHandler<int>? SeekRequested;

    /// <summary>Un ajuste (arrastre o tecla) terminó y dejó tiempos distintos.</summary>
    public event EventHandler? TimingsEdited;

    /// <summary>Cambió <see cref="SelectedWord"/>: se eligió otra palabra, se soltó la selección o la palabra dejó de existir.</summary>
    public event EventHandler? SelectedWordChanged;

    /// <summary>Las frases del proyecto. El control las modifica al ajustar.</summary>
    public IReadOnlyList<LyricLine>? Lines
    {
        get => (IReadOnlyList<LyricLine>?)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    /// <summary>Cambia cada vez que otro modifica los tiempos, para que el control se repinte.</summary>
    public int TimingVersion
    {
        get => (int)GetValue(TimingVersionProperty);
        set => SetValue(TimingVersionProperty, value);
    }

    public int DurationMs
    {
        get => (int)GetValue(DurationMsProperty);
        set => SetValue(DurationMsProperty, value);
    }

    /// <summary>Posición del cursor de reproducción.</summary>
    public int PositionMs
    {
        get => (int)GetValue(PositionMsProperty);
        set => SetValue(PositionMsProperty, value);
    }

    public Waveform? Waveform
    {
        get => (Waveform?)GetValue(WaveformProperty);
        set => SetValue(WaveformProperty, value);
    }

    /// <summary>Mientras se sincroniza, la línea de tiempo se ve pero no se toca.</summary>
    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Mientras suena, la vista sigue al cursor de reproducción.</summary>
    public bool IsFollowing
    {
        get => (bool)GetValue(IsFollowingProperty);
        set => SetValue(IsFollowingProperty, value);
    }

    /// <summary>La palabra seleccionada: la última que se tocó. Las flechas la ajustan.</summary>
    public WordRef? SelectedWord
    {
        get => _selectedWord;
        private set
        {
            if (_selectedWord == value)
                return;

            _selectedWord = value;
            SelectedWordChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private WordRef? _selectedWord;

    internal TimelineViewport Viewport { get; } = new();

    internal bool IsDragging => _drag is not null;

    internal TimelineLayout Layout => new(_canvas.ActualHeight);

    /// <summary>Acerca la vista manteniendo el centro.</summary>
    public void ZoomIn() => ZoomAt(ZoomStep, Viewport.Width / 2);

    /// <summary>Aleja la vista manteniendo el centro.</summary>
    public void ZoomOut() => ZoomAt(1 / ZoomStep, Viewport.Width / 2);

    internal void ZoomAt(double factor, double x)
    {
        _followSuspended = true;
        Viewport.Zoom(factor, x);
        UpdateScrollBar();
        Redraw();
    }

    // ---- Ratón ----

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        PointerDown(e.GetPosition(_canvas), separateEdges: (Keyboard.Modifiers & ModifierKeys.Control) != 0);
        if (_drag is not null)
            _canvas.CaptureMouse();

        e.Handled = true;
    }

    private void EndPointer()
    {
        if (_canvas.IsMouseCaptured)
            _canvas.ReleaseMouseCapture();   // LostMouseCapture termina el arrastre
        else
            PointerUp();
    }

    /// <summary>Empieza un arrastre sobre lo que haya en el punto, o pide saltar a ese instante.</summary>
    internal void PointerDown(Point point, bool separateEdges)
    {
        if (IsReadOnly || Lines is not { } lines)
            return;

        var hit = TimelineHitTest.At(lines, Viewport, Layout, point.X, point.Y, separateEdges);
        if (hit.Kind == TimelineHitKind.Seek)
        {
            RequestSeek(Viewport.XToTime(point.X));
            return;
        }

        SelectedWord = hit.IsWord ? hit.Word : null;
        _drag = new TimelineDrag(lines, hit, DurationMs);
        _dragStartX = point.X;
        _dragMoved = false;
        Redraw();
    }

    internal void PointerMove(Point point)
    {
        if (_drag is { } drag)
        {
            var distance = point.X - _dragStartX;
            if (!_dragMoved && Math.Abs(distance) < DragThresholdPixels)
                return;

            _dragMoved = true;
            drag.Update((int)Math.Round(Viewport.PixelsToMs(distance)));
            Redraw();
            return;
        }

        SetHover(IsReadOnly || Lines is not { } lines
            ? TimelineHit.Seek
            : TimelineHitTest.At(lines, Viewport, Layout, point.X, point.Y, (Keyboard.Modifiers & ModifierKeys.Control) != 0));
    }

    /// <summary>Termina el arrastre. Sin haber movido el ratón es un clic: salta al inicio de lo que se tocó.</summary>
    internal void PointerUp()
    {
        if (_drag is not { } drag)
            return;

        _drag = null;

        if (!_dragMoved)
        {
            if (Lines is { } lines && GetStart(lines, drag.Hit) is { } start)
                RequestSeek(start);
        }
        else if (drag.HasChanged)
        {
            TimingsEdited?.Invoke(this, EventArgs.Empty);
        }

        Redraw();
    }

    /// <summary>Abandona el arrastre en curso y deja los tiempos como estaban.</summary>
    internal void CancelDrag()
    {
        if (_drag is not { } drag)
            return;

        _drag = null;
        drag.Cancel();
        if (_canvas.IsMouseCaptured)
            _canvas.ReleaseMouseCapture();

        Redraw();
    }

    /// <summary>Mueve el inicio de la palabra seleccionada. Devuelve <c>false</c> si no había nada que mover.</summary>
    internal bool Nudge(int deltaMs)
    {
        if (IsReadOnly || _drag is not null || Lines is not { } lines || SelectedWord is not { } word)
            return false;

        if (word.Line >= lines.Count || word.Word >= lines[word.Line].Words.Count
            || lines[word.Line].Words[word.Word].StartMs is not { } start)
        {
            return false;
        }

        if (TimingEdit.MoveStart(lines, word, start + deltaMs) == start)
            return false;

        TimingsEdited?.Invoke(this, EventArgs.Empty);
        Redraw();
        return true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        var steps = e.Delta / 120.0;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            ZoomAt(Math.Pow(ZoomStep, steps), e.GetPosition(_canvas).X);
        }
        else
        {
            // Con Mayús o sin ella: aquí la rueda solo puede desplazar en horizontal.
            _followSuspended = true;
            Viewport.ScrollBy(-steps * Viewport.VisibleMs * 0.1);
            UpdateScrollBar();
            Redraw();
        }

        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        switch (e.Key)
        {
            case Key.Escape when _drag is not null:
                CancelDrag();
                e.Handled = true;
                break;
            case Key.Left or Key.Right when SelectedWord is not null && !IsReadOnly:
                var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? BigNudgeMs : NudgeMs;
                Nudge(e.Key == Key.Left ? -step : step);
                e.Handled = true;
                break;
        }
    }

    private void RequestSeek(double ms) =>
        SeekRequested?.Invoke(this, (int)Math.Clamp(Math.Round(ms), 0, Math.Max(0, DurationMs)));

    private static int? GetStart(IReadOnlyList<LyricLine> lines, TimelineHit hit)
    {
        if (hit.IsWord)
            return hit.Word.Line < lines.Count && hit.Word.Word < lines[hit.Word.Line].Words.Count
                ? lines[hit.Word.Line].Words[hit.Word.Word].StartMs
                : null;

        return hit.Line >= 0 && hit.Line < lines.Count ? TimelineHitTest.GetLineSpan(lines[hit.Line])?.StartMs : null;
    }

    private void SetHover(TimelineHit hit)
    {
        if (hit == _hover)
            return;

        _hover = hit;
        _canvas.Cursor = hit.Kind switch
        {
            TimelineHitKind.WordStart or TimelineHitKind.WordEnd => Cursors.SizeWE,
            TimelineHitKind.WordBody or TimelineHitKind.Line => Cursors.SizeAll,
            _ => Cursors.Arrow,
        };
        Redraw();
    }

    // ---- Cambios que llegan de fuera ----

    private void OnLinesChanged()
    {
        _drag = null;
        SelectedWord = null;
        _hover = TimelineHit.Seek;
        Redraw();
    }

    private void OnTimingsChanged()
    {
        // La selección deja de valer si su palabra ya no existe o perdió su tiempo.
        if (SelectedWord is { } word
            && (Lines is not { } lines || word.Line >= lines.Count || word.Word >= lines[word.Line].Words.Count
                || lines[word.Line].Words[word.Word].StartMs is null))
        {
            SelectedWord = null;
        }

        Redraw();
    }

    private void OnDurationChanged()
    {
        Viewport.DurationMs = DurationMs;
        UpdateScrollBar();
        Redraw();
    }

    private void OnPositionChanged()
    {
        // Sonando, la vista acompaña al cursor salvo que el usuario la haya movido a mano. En pausa
        // la posición solo cambia por un salto, y basta con que el cursor no quede fuera de la vista.
        var follow = _drag is null && !(IsFollowing && _followSuspended);
        if (follow && Viewport.Follow(PositionMs, onlyIfHidden: !IsFollowing))
            UpdateScrollBar();

        Redraw();
    }

    private void OnIsReadOnlyChanged()
    {
        if (IsReadOnly)
        {
            CancelDrag();
            SetHover(TimelineHit.Seek);
        }

        Redraw();
    }

    private void OnScrollBarValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingScrollBar)
            return;

        _followSuspended = true;
        Viewport.ScrollTo(e.NewValue);
        Redraw();
    }

    private void UpdateScrollBar()
    {
        _updatingScrollBar = true;
        _scrollBar.Minimum = 0;
        _scrollBar.Maximum = Viewport.MaxOffsetMs;
        _scrollBar.ViewportSize = Math.Max(1, Viewport.VisibleMs);
        _scrollBar.LargeChange = Math.Max(1, Viewport.VisibleMs * 0.8);
        _scrollBar.SmallChange = Math.Max(1, Viewport.VisibleMs * 0.1);
        _scrollBar.Value = Viewport.OffsetMs;
        _scrollBar.IsEnabled = Viewport.MaxOffsetMs > 0;
        _updatingScrollBar = false;
    }

    private void Redraw() => _canvas.InvalidateVisual();

    /// <summary>Vuelve a dibujar tras un cambio de tema: el lienzo lee sus colores de los recursos solo al pintar.</summary>
    internal void RefreshTheme() => Redraw();

    // ---- Dibujo ----

    private void OnDraw(SKCanvas canvas, double width, double height)
    {
        var layout = new TimelineLayout(height);
        var text = ThemeColor("TextFillColorPrimaryBrush", new SKColor(0xFF, 0xFF, 0xFF));
        var secondary = ThemeColor("TextFillColorSecondaryBrush", new SKColor(0xC5, 0xC5, 0xC5));
        var accent = ThemeColor("AccentFillColorDefaultBrush", new SKColor(0x60, 0xCD, 0xFF));
        var onAccent = ThemeColor("TextOnAccentFillColorPrimaryBrush", new SKColor(0x00, 0x00, 0x00));
        var playheadColor = ThemeColor("HighlightRedBrush", text);

        using var paint = new SKPaint { IsAntialias = true };

        DrawRuler(canvas, paint, width, secondary);
        DrawWaveform(canvas, paint, layout, width, secondary);

        if (Lines is { } lines)
        {
            DrawLines(canvas, paint, layout, width, lines, secondary);
            DrawWords(canvas, paint, layout, width, lines, text, accent, onAccent);
        }

        // Cursor de reproducción.
        var playhead = (float)Viewport.TimeToX(PositionMs);
        if (DurationMs > 0 && playhead >= -1 && playhead <= width + 1)
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = playheadColor;
            canvas.DrawRect(playhead - 0.75f, 0, 1.5f, (float)height, paint);
            canvas.DrawRect(playhead - 3.5f, 0, 7, 5, paint);
        }
    }

    private void DrawRuler(SKCanvas canvas, SKPaint paint, double width, SKColor color)
    {
        if (DurationMs <= 0)
            return;

        var stepMs = RulerStepMs(Viewport.PixelsPerSecond);
        paint.Style = SKPaintStyle.Fill;

        for (var ms = Math.Floor(Viewport.OffsetMs / stepMs) * stepMs; ms <= DurationMs; ms += stepMs)
        {
            var x = (float)Viewport.TimeToX(ms);
            if (x > width)
                break;

            if (x < -60 || ms < 0)
                continue;

            paint.Color = color.WithAlpha((byte)(color.Alpha * 0.55));
            canvas.DrawRect(x, (float)TimelineLayout.RulerHeight - 6, 1, 6, paint);
            paint.Color = color;
            canvas.DrawText(FormatRulerTime(ms, stepMs), x + 4, (float)TimelineLayout.RulerHeight - 6, SKTextAlign.Left, _rulerFont, paint);
        }
    }

    private void DrawWaveform(SKCanvas canvas, SKPaint paint, TimelineLayout layout, double width, SKColor color)
    {
        if (Waveform is not { Count: > 0 } waveform)
            return;

        var middle = (float)(layout.WaveformTop + layout.WaveformHeight / 2);
        var halfHeight = (float)(layout.WaveformHeight / 2);
        paint.Style = SKPaintStyle.Fill;
        paint.Color = color.WithAlpha((byte)(color.Alpha * 0.6));

        // Una columna por píxel: el pico de todo el audio que cae en él.
        for (var x = 0; x < width; x++)
        {
            double from = Viewport.XToTime(x), to = Viewport.XToTime(x + 1);
            if (to < 0)
                continue;

            if (from > DurationMs)
                break;

            var half = Math.Max(0.5f, waveform.GetPeak(from, to) * halfHeight);
            canvas.DrawRect(x, middle - half, 1, half * 2, paint);
        }
    }

    private void DrawLines(SKCanvas canvas, SKPaint paint, TimelineLayout layout, double width, IReadOnlyList<LyricLine> lines, SKColor color)
    {
        paint.Style = SKPaintStyle.Fill;

        for (var l = 0; l < lines.Count; l++)
        {
            if (TimelineHitTest.GetLineSpan(lines[l]) is not { } span)
                continue;

            float left = (float)Viewport.TimeToX(span.StartMs), right = (float)Viewport.TimeToX(span.EndMs);
            if (right < 0 || left > width)
                continue;

            var active = (_drag?.Hit ?? _hover) is { Kind: TimelineHitKind.Line } hit && hit.Line == l;
            paint.Color = color.WithAlpha((byte)(color.Alpha * (active ? 0.75 : 0.4)));
            canvas.DrawRoundRect(new SKRect(left, (float)layout.LineTop, Math.Max(left + 2, right - 1), (float)(layout.LineTop + TimelineLayout.LineHeight)), 4, 4, paint);
        }
    }

    private void DrawWords(
        SKCanvas canvas, SKPaint paint, TimelineLayout layout, double width,
        IReadOnlyList<LyricLine> lines, SKColor text, SKColor accent, SKColor onAccent)
    {
        var top = (float)layout.WordTop;
        var bottom = top + (float)TimelineLayout.WordHeight;
        var metrics = _wordFont.Metrics;
        var baseline = (top + bottom) / 2 - (metrics.Ascent + metrics.Descent) / 2;
        var active = _drag?.Hit ?? _hover;

        for (var l = 0; l < lines.Count; l++)
        {
            var words = lines[l].Words;
            for (var w = 0; w < words.Count; w++)
            {
                if (words[w].StartMs is not { } start || words[w].EndMs is not { } end)
                    continue;

                float left = (float)Viewport.TimeToX(start), right = (float)Viewport.TimeToX(end);
                if (right < 0 || left > width)
                    continue;

                // Un píxel de separación para que dos palabras seguidas se distingan.
                var rect = new SKRect(left, top, Math.Max(left + 2, right - 1), bottom);
                var word = new WordRef(l, w);
                var singing = PositionMs >= start && PositionMs < end && DurationMs > 0;
                var hovered = active.IsWord && active.Word == word;

                paint.Style = SKPaintStyle.Fill;
                paint.Color = singing ? accent : accent.WithAlpha((byte)(accent.Alpha * (hovered ? 0.5 : 0.3)));
                canvas.DrawRoundRect(rect, 4, 4, paint);

                if (SelectedWord == word)
                {
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = 1.5f;
                    paint.Color = text;
                    canvas.DrawRoundRect(rect, 4, 4, paint);
                }

                if (rect.Width < 14)
                    continue;

                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left + 3, rect.Top, rect.Right - 3, rect.Bottom));
                paint.Style = SKPaintStyle.Fill;
                paint.Color = singing ? onAccent : text;
                canvas.DrawText(words[w].Text, rect.Left + 5, baseline, SKTextAlign.Left, _wordFont, paint);
                canvas.Restore();
            }
        }
    }

    private SKColor ThemeColor(string key, SKColor fallback)
    {
        if (TryFindResource(key) is not SolidColorBrush brush)
            return fallback;

        var color = brush.Color;
        return new SKColor(color.R, color.G, color.B, (byte)Math.Clamp(color.A * brush.Opacity, 0, 255));
    }

    // Separación entre marcas de la regla: la menor de la lista que deja sitio a su etiqueta.
    internal static int RulerStepMs(double pixelsPerSecond)
    {
        ReadOnlySpan<int> steps = [100, 200, 500, 1000, 2000, 5000, 10_000, 15_000, 30_000, 60_000, 120_000, 300_000, 600_000];
        foreach (var step in steps)
        {
            if (step * pixelsPerSecond / 1000 >= 64)
                return step;
        }

        return steps[^1];
    }

    internal static string FormatRulerTime(double ms, int stepMs)
    {
        var time = TimeSpan.FromMilliseconds(ms);
        var minutes = (int)time.TotalMinutes;
        return stepMs < 1000
            ? $"{minutes}:{time.Seconds:00}.{time.Milliseconds / 100}"
            : $"{minutes}:{time.Seconds:00}";
    }
}
