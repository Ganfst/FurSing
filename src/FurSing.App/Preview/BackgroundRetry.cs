namespace FurSing.App.Preview;

/// <summary>
/// Cuántas veces vuelve a pintar la vista previa en pausa porque el fondo aún no tenía nada que dibujar (el primer
/// fotograma de un video tarda en llegar). Acotado para que, si nunca llega, no quede nada girando.
/// </summary>
public sealed class BackgroundRetry
{
    public const int MaxAttempts = 40;

    public const int IntervalMs = 100;

    private int _attempts;

    /// <summary>Se llama tras cada pintado; <c>true</c> si hay que volver a pintar dentro de <see cref="IntervalMs"/>.</summary>
    public bool ShouldRetry(bool backgroundHadNothing)
    {
        if (!backgroundHadNothing)
        {
            _attempts = 0;
            return false;
        }

        if (_attempts >= MaxAttempts)
            return false;

        _attempts++;
        return true;
    }

    /// <summary>Una fuente nueva empieza de cero.</summary>
    public void Reset() => _attempts = 0;
}
