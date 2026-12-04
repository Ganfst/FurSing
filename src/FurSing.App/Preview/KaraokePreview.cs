using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FurSing.App.Timeline;
using FurSing.Core.Model;
using FurSing.Rendering;
using SkiaSharp;

namespace FurSing.App.Preview;

/// <summary>
/// Vista previa del video: dibuja el cuadro del instante <see cref="PositionMs"/> con el mismo
/// <see cref="KaraokeRenderer"/> que usa la exportación, ajustado al espacio disponible y
/// centrado conservando la proporción del cuadro.
/// </summary>
/// <remarks>
/// El cuadro se dibuja a su tamaño en pantalla (en píxeles independientes del dispositivo) y no a
/// 1920×1080 reducido: el dibujo escala todas las medidas con la altura, así que se ve igual y cuesta menos.
/// Con <see cref="Quality"/> menor que el original se dibuja en una superficie más pequeña y se estira al mismo
/// rectángulo. Mientras suena se repinta sola, al ritmo de <see cref="FramesPerSecond"/> y con la hora de
/// <see cref="Clock"/>; en pausa solo cuando cambia una propiedad.
/// </remarks>
public sealed class KaraokePreview : UserControl
{
    public static readonly DependencyProperty LinesProperty = Register<IReadOnlyList<LyricLine>?>(nameof(Lines), null);

    /// <summary>El nombre no puede ser <c>Style</c>: ya existe en <see cref="FrameworkElement"/>.</summary>
    /// <summary>El proyecto entero: con él se dibuja también la tarjeta de título, que <see cref="Lines"/> y <see cref="LyricStyle"/> no traen.</summary>
    public static readonly DependencyProperty ProjectProperty = Register<KaraokeProject?>(nameof(Project), null);

    public static readonly DependencyProperty LyricStyleProperty = Register<KaraokeStyle?>(nameof(LyricStyle), null);

    public static readonly DependencyProperty StyleVersionProperty = Register(nameof(StyleVersion), 0);

    public static readonly DependencyProperty TimingVersionProperty = Register(nameof(TimingVersion), 0);

    public static readonly DependencyProperty PositionMsProperty =
        DependencyProperty.Register(nameof(PositionMs), typeof(int), typeof(KaraokePreview),
            new FrameworkPropertyMetadata(0, (d, _) => ((KaraokePreview)d).OnPositionChanged()));

    public static readonly DependencyProperty QualityProperty =
        Register(nameof(Quality), PreviewQuality.Original, preview => preview.ReleaseSurface());

    public static readonly DependencyProperty FramesPerSecondProperty =
        Register(nameof(FramesPerSecond), 30, preview => preview._pacing.Reset());

    public static readonly DependencyProperty IsPlayingProperty =
        Register(nameof(IsPlaying), false, preview => preview.UpdateRenderingHook());

    public static readonly DependencyProperty ClockProperty =
        Register<Func<int>?>(nameof(Clock), null, preview => preview.UpdateRenderingHook());

    public static readonly DependencyProperty BackgroundSourceProperty =
        Register<IBackgroundSource?>(nameof(BackgroundSource), null, preview => preview._retry.Reset());

    public static readonly DependencyProperty AudioLevelProperty =
        Register<Func<int, float>?>(nameof(AudioLevel), null);

    public static readonly DependencyProperty FrameWidthProperty = Register(nameof(FrameWidth), 1920);

    public static readonly DependencyProperty FrameHeightProperty = Register(nameof(FrameHeight), 1080);

    public static readonly DependencyProperty LanguageHintsProperty =
        Register<IReadOnlyList<string>?>(nameof(LanguageHints), null);

    private readonly SkiaCanvas _canvas = new() { UseLayoutRounding = true };
    private readonly FramePacing _pacing = new();
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private KaraokeRenderer? _renderer;
    private SKSurface? _surface;
    private readonly BackgroundRetry _retry = new();
    private readonly DispatcherTimer _retryTimer = new() { Interval = TimeSpan.FromMilliseconds(BackgroundRetry.IntervalMs) };
    private ObservedBackgroundSource? _observed;
    private bool _hooked;

    public KaraokePreview()
    {
        Content = _canvas;
        IsTabStop = false;
        Focusable = false;

        _canvas.Draw += OnDraw;
        _retryTimer.Tick += (_, _) =>
        {
            _retryTimer.Stop();
            Redraw();
        };
        Loaded += (_, _) => UpdateRenderingHook();
        IsVisibleChanged += (_, _) => UpdateRenderingHook();
        Unloaded += (_, _) =>
        {
            UpdateRenderingHook();
            _retryTimer.Stop();
            ReleaseRenderer();
        };
    }

    public IReadOnlyList<LyricLine>? Lines
    {
        get => (IReadOnlyList<LyricLine>?)GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }

    public KaraokeProject? Project
    {
        get => (KaraokeProject?)GetValue(ProjectProperty);
        set => SetValue(ProjectProperty, value);
    }

    public KaraokeStyle? LyricStyle
    {
        get => (KaraokeStyle?)GetValue(LyricStyleProperty);
        set => SetValue(LyricStyleProperty, value);
    }

    /// <summary>Cambia con cada ajuste del estilo: el objeto es el mismo y el control no lo sabría.</summary>
    public int StyleVersion
    {
        get => (int)GetValue(StyleVersionProperty);
        set => SetValue(StyleVersionProperty, value);
    }

    /// <summary>Cambia con cada ajuste de los tiempos de la letra.</summary>
    public int TimingVersion
    {
        get => (int)GetValue(TimingVersionProperty);
        set => SetValue(TimingVersionProperty, value);
    }

    public int PositionMs
    {
        get => (int)GetValue(PositionMsProperty);
        set => SetValue(PositionMsProperty, value);
    }

    /// <summary>Con cuánto detalle se dibuja el cuadro.</summary>
    public PreviewQuality Quality
    {
        get => (PreviewQuality)GetValue(QualityProperty);
        set => SetValue(QualityProperty, value);
    }

    /// <summary>Tope de cuadros por segundo mientras suena.</summary>
    public int FramesPerSecond
    {
        get => (int)GetValue(FramesPerSecondProperty);
        set => SetValue(FramesPerSecondProperty, value);
    }

    /// <summary>Si suena: entonces la vista previa se repinta sola con la hora de <see cref="Clock"/>.</summary>
    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    /// <summary>Posición que se oye ahora, en milisegundos; barata y llamable en cada cuadro. Sin ella se dibuja <see cref="PositionMs"/>.</summary>
    public Func<int>? Clock
    {
        get => (Func<int>?)GetValue(ClockProperty);
        set => SetValue(ClockProperty, value);
    }

    /// <summary>Fondo del cuadro, que pertenece a quien lo pasa; <c>null</c> dibuja el degradado.</summary>
    public IBackgroundSource? BackgroundSource
    {
        get => (IBackgroundSource?)GetValue(BackgroundSourceProperty);
        set => SetValue(BackgroundSourceProperty, value);
    }

    /// <summary>Volumen del audio de 0 a 1 en un instante, para el fondo reactivo; <c>null</c> no mueve el fondo.</summary>
    public Func<int, float>? AudioLevel
    {
        get => (Func<int, float>?)GetValue(AudioLevelProperty);
        set => SetValue(AudioLevelProperty, value);
    }

    /// <summary>Códigos de idioma del proyecto: eligen la fuente de los caracteres que la principal no tiene.</summary>
    public IReadOnlyList<string>? LanguageHints
    {
        get => (IReadOnlyList<string>?)GetValue(LanguageHintsProperty);
        set => SetValue(LanguageHintsProperty, value);
    }

    public int FrameWidth
    {
        get => (int)GetValue(FrameWidthProperty);
        set => SetValue(FrameWidthProperty, value);
    }

    public int FrameHeight
    {
        get => (int)GetValue(FrameHeightProperty);
        set => SetValue(FrameHeightProperty, value);
    }

    private static DependencyProperty Register<T>(string name, T defaultValue, Action<KaraokePreview>? onChanged = null) =>
        DependencyProperty.Register(name, typeof(T), typeof(KaraokePreview),
            new FrameworkPropertyMetadata(defaultValue, (d, _) =>
            {
                var preview = (KaraokePreview)d;
                onChanged?.Invoke(preview);
                preview.Redraw();
            }));

    /// <summary>Pide el ancho disponible y la altura que le corresponde por la proporción, sin pasar de la altura disponible.</summary>
    protected override Size MeasureOverride(Size constraint)
    {
        var ratio = FrameHeight / (double)Math.Max(1, FrameWidth);
        var width = double.IsInfinity(constraint.Width) ? FrameWidth : constraint.Width;
        var height = width * ratio;
        if (height > constraint.Height)
            height = constraint.Height;

        var size = new Size(width, height);
        base.MeasureOverride(size);
        return size;
    }

    private void Redraw() => _canvas.InvalidateVisual();

    /// <summary>Vuelve a dibujar tras un cambio de tema: el lienzo lee sus colores de los recursos solo al pintar.</summary>
    internal void RefreshTheme() => Redraw();

    // Mientras se repinta sola, la posición publicada cada 50 ms no debe añadir cuadros por encima del tope.
    private void OnPositionChanged()
    {
        if (!_hooked)
            Redraw();
    }

    /// <summary>Engancha el repintado de pantalla solo si está cargada, visible, sonando y con reloj; en cualquier otro caso lo suelta.</summary>
    private void UpdateRenderingHook()
    {
        var wanted = IsLoaded && IsVisible && IsPlaying && Clock is not null;
        if (wanted == _hooked)
            return;

        _hooked = wanted;
        if (wanted)
        {
            _pacing.Reset();
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_pacing.ShouldPaint(_watch.Elapsed.TotalMilliseconds, FramesPerSecond))
            Redraw();
    }

    private void ReleaseRenderer()
    {
        _renderer?.Dispose();
        _renderer = null;
        _observed = null;
        ReleaseSurface();
    }

    private void ReleaseSurface()
    {
        _surface?.Dispose();
        _surface = null;
    }

    /// <summary>La fuente de fondo con la que se sabe si dibujó; se conserva mientras la fuente sea la misma.</summary>
    private ObservedBackgroundSource? CurrentBackground()
    {
        if (BackgroundSource is not { } source)
            return _observed = null;

        if (_observed is null || !ReferenceEquals(_observed.Inner, source))
            _observed = new ObservedBackgroundSource(source);

        return _observed;
    }

    private void OnDraw(SKCanvas canvas, double availableWidth, double availableHeight)
    {
        if (FrameWidth <= 0 || FrameHeight <= 0)
            return;

        // Todo en píxeles enteros del dispositivo: un tamaño o un desplazamiento fraccionarios dejan una columna sin cubrir
        // en un borde o mezclan el otro con el fondo. El lado que limita ocupa su caja entera; el otro se deduce de la
        // proporción, así que puede desviarse un píxel de 16:9.
        var dpi = VisualTreeHelper.GetDpi(this);
        var boxWidth = (int)Math.Round(availableWidth * dpi.DpiScaleX);
        var boxHeight = (int)Math.Round(availableHeight * dpi.DpiScaleY);
        int width, height;
        if ((double)boxWidth / FrameWidth <= (double)boxHeight / FrameHeight)
        {
            width = boxWidth;
            height = Math.Min(boxHeight, (int)Math.Round((double)boxWidth * FrameHeight / FrameWidth));
        }
        else
        {
            height = boxHeight;
            width = Math.Min(boxWidth, (int)Math.Round((double)boxHeight * FrameWidth / FrameHeight));
        }

        if (width < 2 || height < 2)
            return;

        var left = (boxWidth - width) / 2;
        var top = (boxHeight - height) / 2;

        _renderer ??= new KaraokeRenderer();
        var background = CurrentBackground();
        background?.ForgetLastDraw();
        _renderer.BackgroundSource = background;
        _renderer.AudioLevel = AudioLevel;
        _renderer.LanguageHints = LanguageHints ?? Array.Empty<string>();

        var timeMs = _hooked && Clock is { } clock ? clock() : PositionMs;

        // El lienzo llega escalado a píxeles independientes del dispositivo; el cuadro se dibuja en los del dispositivo.
        canvas.Save();
        canvas.ResetMatrix();
        canvas.Translate(left, top);
        canvas.ClipRect(new SKRect(0, 0, width, height));
        if (Quality == PreviewQuality.Original)
        {
            DrawFrame(canvas, width, height, timeMs);
        }
        else
        {
            var (surfaceWidth, surfaceHeight) = PreviewSurfaceSize.For(Quality, width, height);
            DrawReduced(canvas, width, height, surfaceWidth, surfaceHeight, timeMs);
        }

        canvas.Restore();

        // En pausa nada vuelve a pintar solo: si el fondo aún no tenía su primer fotograma, se vuelve a intentar.
        if (!_hooked && _retry.ShouldRetry(background is { HadNothing: true }) && !_retryTimer.IsEnabled)
            _retryTimer.Start();
    }

    private void DrawFrame(SKCanvas canvas, int width, int height, int timeMs)
    {
        if (Project is { } project)
            _renderer!.Draw(canvas, width, height, project, timeMs);
        else
            _renderer!.Draw(canvas, width, height, Lines ?? Array.Empty<LyricLine>(), LyricStyle ?? new KaraokeStyle(), timeMs);
    }

    /// <summary>Dibuja el cuadro en la superficie pequeña, que se reutiliza entre cuadros, y la estira al rectángulo final con filtro lineal.</summary>
    private void DrawReduced(SKCanvas canvas, int width, int height, int surfaceWidth, int surfaceHeight, int timeMs)
    {
        if (_surface is null || _surface.Canvas.DeviceClipBounds.Width != surfaceWidth
                             || _surface.Canvas.DeviceClipBounds.Height != surfaceHeight)
        {
            ReleaseSurface();
            _surface = SKSurface.Create(new SKImageInfo(surfaceWidth, surfaceHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        }

        if (_surface is null)
        {
            DrawFrame(canvas, width, height, timeMs);
            return;
        }

        _surface.Canvas.Clear(SKColors.Transparent);
        DrawFrame(_surface.Canvas, surfaceWidth, surfaceHeight, timeMs);
        using var image = _surface.Snapshot();
        canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear));
    }
}
