using System.Buffers.Binary;

namespace FurSing.Core.Audio;

/// <summary>
/// Forma de onda resumida de un audio: el pico de amplitud, de 0 a 1, de cada tramo de duración fija.
/// Es lo que dibuja la línea de tiempo; no sirve para reproducir.
/// </summary>
public sealed class Waveform
{
    /// <summary>Duración por defecto de cada tramo, en milisegundos.</summary>
    public const int DefaultBucketMs = 10;

    private readonly float[] _peaks;

    public Waveform(float[] peaks, int bucketMs)
    {
        ArgumentNullException.ThrowIfNull(peaks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bucketMs);

        _peaks = peaks;
        BucketMs = bucketMs;
    }

    /// <summary>Duración de cada tramo, en milisegundos.</summary>
    public int BucketMs { get; }

    /// <summary>Número de tramos.</summary>
    public int Count => _peaks.Length;

    /// <summary>Pico del tramo <paramref name="index"/>, de 0 a 1.</summary>
    public float this[int index] => _peaks[index];

    /// <summary>
    /// Pico máximo entre dos instantes. Un intervalo más corto que un tramo devuelve el pico del tramo
    /// que lo contiene; fuera del audio devuelve 0.
    /// </summary>
    public float GetPeak(double startMs, double endMs)
    {
        if (_peaks.Length == 0 || endMs < startMs || endMs < 0)
            return 0;

        var first = Math.Max(0, (int)Math.Floor(startMs / BucketMs));
        if (first >= _peaks.Length)
            return 0;

        var last = Math.Min(_peaks.Length - 1, (int)Math.Ceiling(endMs / BucketMs) - 1);
        var peak = _peaks[first];
        for (var i = first + 1; i <= last; i++)
            peak = Math.Max(peak, _peaks[i]);

        return peak;
    }

    /// <summary>
    /// Calcula la forma de onda de un audio PCM entrelazado y little-endian. Admite enteros de 8, 16, 24
    /// y 32 bits y coma flotante de 32 bits; con cualquier otro formato devuelve una forma de onda
    /// vacía, porque no poder dibujarla no debe impedir cargar el audio.
    /// </summary>
    public static Waveform FromPcm(
        ReadOnlySpan<byte> pcm,
        int sampleRate,
        int channels,
        int bitsPerSample,
        bool isFloat,
        int bucketMs = DefaultBucketMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bucketMs);

        var supported = isFloat ? bitsPerSample == 32 : bitsPerSample is 8 or 16 or 24 or 32;
        if (!supported || sampleRate <= 0 || channels <= 0)
            return new Waveform([], bucketMs);

        var bytesPerSample = bitsPerSample / 8;
        var frameSize = bytesPerSample * channels;
        long frames = pcm.Length / frameSize;
        if (frames == 0)
            return new Waveform([], bucketMs);

        // Los límites de cada tramo se calculan con enteros a partir del número de tramo, no sumando
        // un tamaño redondeado: con 22050 Hz y tramos de 10 ms el redondeo acumularía un desfase.
        long framesPerSecondTimesBucket = (long)sampleRate * bucketMs;
        var bucketCount = (int)((frames * 1000 + framesPerSecondTimesBucket - 1) / framesPerSecondTimesBucket);
        var peaks = new float[bucketCount];

        for (var bucket = 0; bucket < bucketCount; bucket++)
        {
            var firstFrame = (bucket * framesPerSecondTimesBucket + 999) / 1000;
            var endFrame = Math.Min(frames, ((bucket + 1) * framesPerSecondTimesBucket + 999) / 1000);
            if (endFrame <= firstFrame)
                continue;

            var samples = pcm.Slice((int)(firstFrame * frameSize), (int)((endFrame - firstFrame) * frameSize));
            peaks[bucket] = Math.Min(1f, PeakOf(samples, bytesPerSample, isFloat));
        }

        return new Waveform(peaks, bucketMs);
    }

    private static float PeakOf(ReadOnlySpan<byte> samples, int bytesPerSample, bool isFloat)
    {
        var peak = 0f;

        switch (bytesPerSample)
        {
            case 2:
                for (var i = 0; i + 1 < samples.Length; i += 2)
                    peak = Math.Max(peak, Math.Abs(BinaryPrimitives.ReadInt16LittleEndian(samples[i..]) / 32768f));
                break;

            case 1:
                // El PCM de 8 bits no tiene signo: el silencio es 128.
                foreach (var sample in samples)
                    peak = Math.Max(peak, Math.Abs((sample - 128) / 128f));
                break;

            case 3:
                for (var i = 0; i + 2 < samples.Length; i += 3)
                {
                    var value = samples[i] | (samples[i + 1] << 8) | ((sbyte)samples[i + 2] << 16);
                    peak = Math.Max(peak, Math.Abs(value / 8388608f));
                }

                break;

            case 4 when isFloat:
                for (var i = 0; i + 3 < samples.Length; i += 4)
                {
                    var value = Math.Abs(BinaryPrimitives.ReadSingleLittleEndian(samples[i..]));
                    if (!float.IsNaN(value))
                        peak = Math.Max(peak, value);
                }

                break;

            case 4:
                for (var i = 0; i + 3 < samples.Length; i += 4)
                    peak = Math.Max(peak, Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(samples[i..]) / 2147483648f));
                break;
        }

        return peak;
    }
}
