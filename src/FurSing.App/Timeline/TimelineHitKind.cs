namespace FurSing.App.Timeline;

/// <summary>Qué clase de elemento hay bajo el ratón en la línea de tiempo.</summary>
public enum TimelineHitKind
{
    /// <summary>Nada que se pueda arrastrar: un clic lleva la reproducción a ese instante.</summary>
    Seek,

    /// <summary>El cuerpo de una palabra: arrastrarlo la desplaza entera.</summary>
    WordBody,

    /// <summary>El borde izquierdo de una palabra: arrastrarlo cambia cuándo empieza.</summary>
    WordStart,

    /// <summary>El borde derecho de una palabra: arrastrarlo cambia cuándo termina.</summary>
    WordEnd,

    /// <summary>La franja de una frase: arrastrarla desplaza todas sus palabras.</summary>
    Line,
}
