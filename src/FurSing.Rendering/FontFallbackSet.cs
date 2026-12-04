using System.Globalization;
using SkiaSharp;

namespace FurSing.Rendering;

/// <summary>
/// Todo lo que depende de una tipografía principal para dibujar caracteres que ella no tiene: qué tipografía de
/// reserva dibuja cada carácter, los tramos de cada palabra y las fuentes ya preparadas. Se resuelve cada carácter y
/// cada palabra una sola vez, para que dibujar un cuadro solo consulte diccionarios. No es segura entre hilos.
/// </summary>
public sealed class FontFallbackSet : IDisposable
{
    // Inclinación que se simula cuando la familia no trae cursiva propia (la de una cursiva sintética de Skia).
    private const float ItalicSkew = -0.25f;

    private static readonly string[] IgnoredTags = ["und", "mul", "mis", "zxx"];

    private sealed class Face(SKTypeface typeface, bool ownsTypeface, bool isColor)
    {
        public SKTypeface Typeface { get; } = typeface;
        public bool OwnsTypeface { get; } = ownsTypeface;
        public bool IsColor { get; } = isColor;
        public SKFont Font { get; } = new(typeface, 1f)
        {
            Edging = SKFontEdging.Antialias,
            Subpixel = false,
            LinearMetrics = false,
        };

        public void ApplySlant(bool slant)
        {
            if (slant)
                Font.SkewX = ItalicSkew;
        }
    }

    private readonly List<Face> _faces = [];
    private readonly Dictionary<int, int> _faceOf = [];
    private readonly Dictionary<string, IReadOnlyList<TextRun>> _runs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<TextRun>> _clusters = new(StringComparer.Ordinal);
    private readonly SKFontStyle _style;
    private readonly string[]? _hints;
    private readonly Func<int, string[]?, SKTypeface?> _match;
    private bool _disposed;

    /// <param name="primary">Tipografía principal; la posee quien la entrega.</param>
    /// <param name="match">Busca una tipografía que tenga un punto de código, con las etiquetas de idioma; <c>null</c> usa el gestor de fuentes del sistema. Existe para las pruebas.</param>
    public FontFallbackSet(
        SKTypeface primary, SKFontStyle style, IReadOnlyList<string> languages, Func<int, string[]?, SKTypeface?>? match = null)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(languages);

        _style = style;
        _hints = FilterTags(languages);
        _match = match ?? MatchInSystem(primary.FamilyName);
        _faces.Add(NewFace(primary, false));
    }

    /// <summary>Cantidad de tipografías de reserva halladas hasta ahora.</summary>
    public int FallbackCount => _faces.Count - 1;

    /// <summary>Tramos de una palabra; la misma lista para el mismo texto.</summary>
    public IReadOnlyList<TextRun> Runs(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (_runs.TryGetValue(text, out var cached))
            return cached;

        var runs = TextRunSplitter.Split(text, FaceOf, IsColorFace);
        _runs[text] = runs;
        return runs;
    }

    /// <summary>
    /// Los mismos tramos de <see cref="Runs"/> partidos por grupos de caracteres, uno por tramo: lo que se dibuja y se
    /// mide cuando hay espacio extra entre letras. Un grupo nunca se parte (un emoji o una letra con su acento).
    /// </summary>
    public IReadOnlyList<TextRun> Clusters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (_clusters.TryGetValue(text, out var cached))
            return cached;

        var clusters = new List<TextRun>();
        foreach (var run in Runs(text))
        {
            if (run.IsColor)
            {
                clusters.Add(run);
                continue;
            }

            var elements = StringInfo.GetTextElementEnumerator(run.Text);
            while (elements.MoveNext())
                clusters.Add(new TextRun((string)elements.Current, run.Face, false));
        }

        _clusters[text] = clusters;
        return clusters;
    }

    /// <summary>
    /// Ancho de un texto con <paramref name="spacing"/> píxeles tras cada grupo de caracteres salvo el último. Suma lo
    /// mismo y en el mismo orden que el dibujo, así que el resaltado termina donde termina la palabra.
    /// </summary>
    public float MeasureSpaced(string text, float size, float spacing)
    {
        var clusters = Clusters(text);
        var total = 0f;
        for (var i = 0; i < clusters.Count; i++)
        {
            total += GetFont(clusters[i].Face, size).MeasureText(clusters[i].Text);
            if (i < clusters.Count - 1)
                total += spacing;
        }

        return total;
    }

    /// <summary>Ancho de un texto: la suma de los avances de sus tramos. Es la función que recibe <see cref="FrameLayout.Compute"/>.</summary>
    public float Measure(string text, float size)
    {
        var total = 0f;
        foreach (var run in Runs(text))
            total += GetFont(run.Face, size).MeasureText(run.Text);
        return total;
    }

    /// <summary>Fuente reutilizada de una tipografía del conjunto, con el tamaño pedido.</summary>
    public SKFont GetFont(int face, float size)
    {
        var font = _faces[face].Font;
        font.Size = size;
        return font;
    }

    /// <summary>Tipografía que dibuja un punto de código: 0 la principal, k &gt; 0 una de reserva, -1 ninguna.</summary>
    public int FaceOf(int codePoint)
    {
        if (_faceOf.TryGetValue(codePoint, out var known))
            return known;

        var face = Resolve(codePoint);
        _faceOf[codePoint] = face;
        return face;
    }

    /// <summary>Indica si la tipografía tiene glifos de color.</summary>
    public bool IsColorFace(int face) => _faces[face].IsColor;

    /// <summary>Libera las tipografías de reserva y las fuentes. La principal no se libera.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        foreach (var face in _faces)
        {
            face.Font.Dispose();
            if (face.OwnsTypeface)
                face.Typeface.Dispose();
        }

        _faces.Clear();
        _faceOf.Clear();
        _runs.Clear();
        _clusters.Clear();
    }

    private int Resolve(int codePoint)
    {
        if (HasGlyph(_faces[0].Font, codePoint))
            return 0;

        var candidate = _match(codePoint, _hints);
        if (candidate is null)
            return -1;

        var index = _faces.FindIndex(f => f.Typeface.Handle == candidate.Handle);
        if (index >= 0)
        {
            // El gestor puede devolver otra vez el mismo objeto: no se libera dos veces.
            if (!ReferenceEquals(_faces[index].Typeface, candidate))
                candidate.Dispose();
            return HasGlyph(_faces[index].Font, codePoint) ? index : -1;
        }

        using (var probe = new SKFont(candidate, 1f))
        {
            if (!HasGlyph(probe, codePoint))
            {
                candidate.Dispose();
                return -1;
            }
        }

        _faces.Add(NewFace(candidate, true));
        return _faces.Count - 1;
    }

    private Face NewFace(SKTypeface typeface, bool owns)
    {
        var face = new Face(typeface, owns, HasColorGlyphs(typeface));
        face.ApplySlant(_style.Slant != SKFontStyleSlant.Upright && typeface.FontSlant == SKFontStyleSlant.Upright);
        return face;
    }

    private static bool HasGlyph(SKFont font, int codePoint) => font.GetGlyphs([codePoint])[0] != 0;

    private static bool HasColorGlyphs(SKTypeface typeface)
    {
        var tags = typeface.GetTableTags();
        return Array.Exists(tags, tag => tag == Tag("COLR") || tag == Tag("CBDT") || tag == Tag("sbix") || tag == Tag("SVG "));
    }

    private static uint Tag(string name) => (uint)(name[0] << 24 | name[1] << 16 | name[2] << 8 | name[3]);

    private Func<int, string[]?, SKTypeface?> MatchInSystem(string family) =>
        (codePoint, hints) => SKFontManager.Default.MatchCharacter(family, _style, hints, codePoint);

    private static string[]? FilterTags(IReadOnlyList<string> languages)
    {
        var tags = new List<string>();
        foreach (var language in languages)
        {
            var tag = language?.Trim();
            if (string.IsNullOrEmpty(tag)
                || Array.Exists(IgnoredTags, ignored => string.Equals(ignored, tag, StringComparison.OrdinalIgnoreCase))
                || tags.Exists(known => string.Equals(known, tag, StringComparison.OrdinalIgnoreCase)))
                continue;
            tags.Add(tag);
        }

        return tags.Count == 0 ? null : [.. tags];
    }
}
