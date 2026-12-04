namespace FurSing.App.Preview;

/// <summary>
/// Reloj suave de la vista previa. El reproductor da su posición a saltos (un búfer cada vez); entre saltos esta
/// clase avanza con el tiempo transcurrido. Nunca retrocede mientras suena sin interrupción, nunca pasa de la
/// posición real en más de <see cref="MaxAheadMs"/> y sigue al instante un salto o una pausa. Recibe el tiempo
/// como número: no lee ningún reloj.
/// </summary>
public sealed class SmoothClock
{
    /// <summary>Lo máximo que el reloj puede ir por delante de la última posición dada por el reproductor.</summary>
    public const int MaxAheadMs = 100;

    /// <summary>Diferencia entre la posición nueva y la estimada a partir de la cual se trata como un salto, no como un paso.</summary>
    public const int SeekThresholdMs = 150;

    private bool _running;
    private int _anchorMs;
    private double _anchorAtMs;
    private int _lastMs;

    /// <summary>Olvida lo anterior: la próxima lectura devuelve la posición dada tal cual. Se llama al saltar a otra posición.</summary>
    public void Reset() => _running = false;

    /// <summary>
    /// Posición que se oye en <paramref name="nowMs"/>, dado lo que informa el reproductor en ese mismo instante.
    /// </summary>
    /// <param name="steppedMs">Posición del reproductor, que avanza a saltos.</param>
    /// <param name="nowMs">Marca de tiempo de esta lectura, en milisegundos y creciente.</param>
    /// <param name="playing">Si está sonando; en pausa se devuelve la posición del reproductor sin más.</param>
    public int Read(int steppedMs, double nowMs, bool playing)
    {
        if (!playing || !_running)
        {
            _running = playing;
            _anchorMs = steppedMs;
            _anchorAtMs = nowMs;
            _lastMs = steppedMs;
            return steppedMs;
        }

        if (steppedMs != _anchorMs)
        {
            if (Math.Abs(steppedMs - Estimate(nowMs)) > SeekThresholdMs)
            {
                _anchorMs = steppedMs;
                _anchorAtMs = nowMs;
                _lastMs = steppedMs;
                return steppedMs;
            }

            // Un paso hacia atrás sin llegar a ser un salto es ruido del reloj del dispositivo: se ignora.
            if (steppedMs > _anchorMs)
            {
                _anchorMs = steppedMs;
                _anchorAtMs = nowMs;
            }
        }

        // El tope parte de la posición más alta oída: un paso atrás ignorado no puede hacer retroceder al reloj.
        var value = Math.Max(_lastMs, Estimate(nowMs));
        value = Math.Min(value, Math.Max(steppedMs, _anchorMs) + MaxAheadMs);
        _lastMs = value;
        return value;
    }

    private int Estimate(double nowMs)
    {
        var elapsed = Math.Clamp(nowMs - _anchorAtMs, 0, MaxAheadMs);
        return _anchorMs + (int)elapsed;
    }
}
