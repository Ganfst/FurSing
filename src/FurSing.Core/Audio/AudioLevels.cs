namespace FurSing.Core.Audio;

/// <summary>
/// Volumen del audio a lo largo del tiempo, de 0 a 1, para que el fondo se mueva con la música. Sale de los picos
/// de la forma de onda y se calcula entero de una vez: así la vista previa y la exportación, que piden los instantes
/// en distinto orden, obtienen el mismo valor.
/// </summary>
public sealed class AudioLevels
{
    /// <summary>Tiempo que tarda el nivel en alcanzar un sonido que sube.</summary>
    public const double AttackMs = 30;

    /// <summary>Tiempo que tarda el nivel en soltar un sonido que baja.</summary>
    public const double ReleaseMs = 250;

    private readonly float[] _levels;
    private readonly int _bucketMs;

    private AudioLevels(float[] levels, int bucketMs)
    {
        _levels = levels;
        _bucketMs = bucketMs;
    }

    /// <summary>Nivel en <paramref name="timeMs"/>; 0 fuera del audio.</summary>
    public float At(int timeMs)
    {
        if (timeMs < 0)
            return 0;

        var index = timeMs / _bucketMs;
        return index < _levels.Length ? _levels[index] : 0;
    }

    /// <summary>Construye la función de nivel de una forma de onda. Un audio en silencio o vacío da siempre 0.</summary>
    public static Func<int, float> Create(Waveform waveform)
    {
        ArgumentNullException.ThrowIfNull(waveform);
        return new AudioLevels(Envelope(waveform), waveform.BucketMs).At;
    }

    // Se normaliza por el pico más alto de la canción para que una canción baja también se mueva.
    private static float[] Envelope(Waveform waveform)
    {
        var count = waveform.Count;
        var levels = new float[count];
        var loudest = 0f;
        for (var i = 0; i < count; i++)
        {
            var peak = waveform[i];
            if (!float.IsNaN(peak))
                loudest = Math.Max(loudest, peak);
        }

        if (loudest <= 0)
            return levels;

        var attack = 1 - Math.Exp(-waveform.BucketMs / AttackMs);
        var release = 1 - Math.Exp(-waveform.BucketMs / ReleaseMs);
        var level = 0.0;
        for (var i = 0; i < count; i++)
        {
            var peak = float.IsNaN(waveform[i]) ? 0 : Math.Max(0, waveform[i]) / loudest;
            level += (peak - level) * (peak > level ? attack : release);
            levels[i] = (float)Math.Clamp(level, 0, 1);
        }

        return levels;
    }
}
