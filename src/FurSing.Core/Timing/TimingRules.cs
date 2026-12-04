namespace FurSing.Core.Timing;

/// <summary>Constantes de las reglas de sincronización. Todos los tiempos son milisegundos.</summary>
public static class TimingRules
{
    /// <summary>Distancia mínima entre los inicios de dos palabras sincronizadas consecutivas y duración mínima de una palabra.</summary>
    public const int MinWordMs = 50;

    /// <summary>Tope por defecto de la duración de la última palabra de una frase.</summary>
    public const int DefaultPhraseEndCapMs = 1500;

    /// <summary>Valor mínimo válido del tope de fin de frase.</summary>
    public const int MinPhraseEndCapMs = 300;

    /// <summary>Valor máximo válido del tope de fin de frase.</summary>
    public const int MaxPhraseEndCapMs = 10_000;

    /// <summary>Máximo de la compensación de latencia; el rango válido es 0..<see cref="MaxLatencyMs"/>.</summary>
    public const int MaxLatencyMs = 1000;

    /// <summary>Retardo mínimo de la cola de teclas que se tiene en cuenta; por debajo se ignora.</summary>
    public const int MinQueueDelayMs = 20;

    /// <summary>Retardo máximo de la cola de teclas que se tiene en cuenta; por encima se ignora.</summary>
    public const int MaxQueueDelayMs = 500;

    /// <summary>Margen previo a la última palabra sincronizada con el que se reanuda la sincronización.</summary>
    public const int PreRollMs = 2000;

    /// <summary>Espacio mínimo que debe quedar tras una posición de inicio para que sea utilizable.</summary>
    public const int MinLeadInMs = 500;

    /// <summary>Guarda contra volver a marcar la palabra repetida al reanudar la sincronización.</summary>
    public const int ResumeGuardMs = 150;
}
