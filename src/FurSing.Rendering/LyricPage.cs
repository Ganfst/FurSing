namespace FurSing.Rendering;

/// <summary>
/// Una página de letra: las frases que se ven a la vez. Solo existen páginas con al menos una palabra
/// sincronizada, así que todos sus tiempos son válidos.
/// </summary>
/// <param name="FirstLine">Índice de la primera frase de la página.</param>
/// <param name="LineCount">Número de frases de la página (sin contar las vacías).</param>
/// <param name="StartMs">Inicio de la primera palabra sincronizada de la página.</param>
/// <param name="EndMs">Fin de la última palabra sincronizada de la página.</param>
/// <param name="ShowMs">Instante en que la página aparece (incluido).</param>
/// <param name="HideMs">Instante en que la página desaparece (excluido).</param>
public sealed record LyricPage(int FirstLine, int LineCount, int StartMs, int EndMs, int ShowMs, int HideMs)
{
    private IReadOnlyList<int>? _lines;

    /// <summary>Índices de las frases de la página, en orden. Las frases sin palabras no se incluyen.</summary>
    public IReadOnlyList<int> Lines
    {
        get => _lines ??= Enumerable.Range(FirstLine, LineCount).ToArray();
        init => _lines = value;
    }
}
