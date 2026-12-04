namespace FurSing.Core.Model;

/// <summary>Apariencia del karaoke. Los valores iniciales son el estilo predeterminado de FurSing.</summary>
public sealed class KaraokeStyle
{
    private double _letterSpacing = 0;
    private double _wordSpacing = 100;
    private double _outlineOpacity = 80;
    private double _outlineWidth = 8;
    private double _shadowOpacity = 60;
    private double _shadowOffset = 0;
    private double _shadowBlur = 0;
    private double _verticalMargin = 6;
    private int _transitionMs = StyleLimits.DefaultTransitionMs;
    private double _slideSeconds = StyleLimits.DefaultSlideSeconds;
    private int _slideTransitionMs = StyleLimits.DefaultSlideTransitionMs;
    private double _backgroundDim = 0;
    private double _reactiveStrength = StyleLimits.DefaultReactiveStrength;
    private List<string> _backgroundImages = [];

    /// <summary>Ruta de la imagen de fondo; <c>null</c> para usar el fondo predeterminado.</summary>
    public string? Background { get; set; }

    /// <summary>Qué fuente dibuja el fondo. Un proyecto nuevo usa el degradado.</summary>
    public BackgroundMode BackgroundMode { get; set; } = BackgroundMode.Default;

    /// <summary>Imágenes del modo <see cref="BackgroundMode.Slideshow"/>, en orden; nunca es <c>null</c>.</summary>
    public List<string> BackgroundImages
    {
        get => _backgroundImages;
        set => _backgroundImages = value ?? [];
    }

    /// <summary>Segundos que permanece cada imagen del pase de imágenes.</summary>
    public double SlideSeconds
    {
        get => _slideSeconds;
        set => _slideSeconds = StyleLimits.ClampSlideSeconds(value);
    }

    /// <summary>Duración del fundido entre dos imágenes; 0 es un corte.</summary>
    public int SlideTransitionMs
    {
        get => _slideTransitionMs;
        set => _slideTransitionMs = StyleLimits.ClampSlideTransitionMs(value);
    }

    /// <summary>Video del modo <see cref="BackgroundMode.Video"/>; se repite y su sonido se ignora.</summary>
    public string? BackgroundVideo { get; set; }

    /// <summary>% de negro sobre el fondo para que la letra se lea.</summary>
    public double BackgroundDim
    {
        get => _backgroundDim;
        set => _backgroundDim = StyleLimits.ClampBackgroundDim(value);
    }

    /// <summary>El fondo se mueve con la música.</summary>
    public bool BackgroundReactive { get; set; }

    /// <summary>Cuánto se mueve el fondo reactivo, en %.</summary>
    public double ReactiveStrength
    {
        get => _reactiveStrength;
        set => _reactiveStrength = StyleLimits.ClampReactiveStrength(value);
    }

    public string FontFamily { get; set; } = "Segoe UI";

    public double FontSize { get; set; } = 64;

    /// <summary>Color de la letra que aún no se ha cantado.</summary>
    public RgbColor TextColor { get; set; } = new(0xFF, 0xFF, 0xFF);

    /// <summary>Color que avanza sobre cada palabra mientras se canta.</summary>
    public RgbColor HighlightColor { get; set; } = new(0xFF, 0x3B, 0x30);

    /// <summary>Interlineado como múltiplo del tamaño de fuente.</summary>
    public double LineSpacing { get; set; } = 1.2;

    public LyricsAlignment Alignment { get; set; } = LyricsAlignment.Center;

    /// <summary>Número de frases visibles a la vez.</summary>
    public int LinesToDisplay { get; set; } = 2;

    /// <summary>Hoy el texto se dibuja siempre en negrita.</summary>
    public bool Bold { get; set; } = true;

    public bool Italic { get; set; }

    /// <summary>Espacio extra tras cada carácter, en % del tamaño de fuente.</summary>
    public double LetterSpacing
    {
        get => _letterSpacing;
        set => _letterSpacing = StyleLimits.ClampLetterSpacing(value);
    }

    /// <summary>Espacio entre palabras, en % del espacio propio de la fuente.</summary>
    public double WordSpacing
    {
        get => _wordSpacing;
        set => _wordSpacing = StyleLimits.ClampWordSpacing(value);
    }

    public RgbColor OutlineColor { get; set; } = new(0x00, 0x00, 0x00);

    /// <summary>Opacidad del contorno en %.</summary>
    public double OutlineOpacity
    {
        get => _outlineOpacity;
        set => _outlineOpacity = StyleLimits.ClampOutlineOpacity(value);
    }

    /// <summary>Grosor del contorno en % del tamaño de fuente; 0 es sin contorno.</summary>
    public double OutlineWidth
    {
        get => _outlineWidth;
        set => _outlineWidth = StyleLimits.ClampOutlineWidth(value);
    }

    public RgbColor ShadowColor { get; set; } = new(0x00, 0x00, 0x00);

    /// <summary>Opacidad de la sombra en %.</summary>
    public double ShadowOpacity
    {
        get => _shadowOpacity;
        set => _shadowOpacity = StyleLimits.ClampShadowOpacity(value);
    }

    /// <summary>Distancia de la sombra hacia abajo y a la derecha, en % del tamaño de fuente; 0 es sin sombra.</summary>
    public double ShadowOffset
    {
        get => _shadowOffset;
        set => _shadowOffset = StyleLimits.ClampShadowOffset(value);
    }

    /// <summary>Desenfoque de la sombra en % del tamaño de fuente.</summary>
    public double ShadowBlur
    {
        get => _shadowBlur;
        set => _shadowBlur = StyleLimits.ClampShadowBlur(value);
    }

    /// <summary>Distancia al borde superior o inferior en % del alto del cuadro; no cuenta en el centro.</summary>
    public double VerticalMargin
    {
        get => _verticalMargin;
        set => _verticalMargin = StyleLimits.ClampVerticalMargin(value);
    }

    /// <summary>Se dibuja en mayúsculas sin cambiar el texto guardado.</summary>
    public TextCase TextCase { get; set; } = TextCase.AsTyped;

    public VerticalPosition VerticalPosition { get; set; } = VerticalPosition.Middle;

    /// <summary>Cómo aparece una página de frases.</summary>
    public PageTransition PageIn { get; set; } = PageTransition.Fade;

    /// <summary>Cómo desaparece una página de frases.</summary>
    public PageTransition PageOut { get; set; } = PageTransition.Fade;

    /// <summary>Duración de cada una de las dos transiciones; 0 equivale a ninguna.</summary>
    public int TransitionMs
    {
        get => _transitionMs;
        set => _transitionMs = StyleLimits.ClampTransitionMs(value);
    }

    /// <summary>Efecto de las palabras que no tienen uno propio.</summary>
    public WordEffect WordEffect { get; set; } = WordEffect.Wipe;
}
