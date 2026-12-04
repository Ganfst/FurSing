namespace FurSing.App.Preview;

/// <summary>
/// Decide en qué cuadros de pantalla se pinta la vista previa para no pasar de los cuadros por segundo pedidos.
/// Lleva el instante ideal del próximo cuadro y no el del último pintado: a 24 cuadros sobre una pantalla de 60 Hz
/// los cuadros caen cada 33 y 50 ms, y solo así el promedio sale en 24. Recibe el tiempo como número.
/// </summary>
public sealed class FramePacing
{
    /// <summary>Lo que puede adelantarse un cuadro de pantalla al instante ideal sin que se salte: la irregularidad normal del reloj de pantalla.</summary>
    public const double ToleranceMs = 2;

    private double _dueMs = double.NaN;

    /// <summary>Vuelve a empezar: el próximo cuadro se pinta siempre.</summary>
    public void Reset() => _dueMs = double.NaN;

    /// <summary>
    /// <c>true</c> si en <paramref name="nowMs"/> toca pintar con <paramref name="framesPerSecond"/>. Si el
    /// programa va retrasado más de un cuadro, no intenta recuperarlos: sigue desde ahora.
    /// </summary>
    public bool ShouldPaint(double nowMs, int framesPerSecond)
    {
        var interval = 1000.0 / Math.Max(1, framesPerSecond);
        if (double.IsNaN(_dueMs))
        {
            _dueMs = nowMs + interval;
            return true;
        }

        if (nowMs + ToleranceMs < _dueMs)
            return false;

        _dueMs += interval;
        if (_dueMs <= nowMs)
            _dueMs = nowMs + interval;

        return true;
    }
}
