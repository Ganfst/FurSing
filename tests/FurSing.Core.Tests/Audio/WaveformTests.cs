using System.Buffers.Binary;
using FurSing.Core.Audio;

namespace FurSing.Core.Tests.Audio;

public class WaveformTests
{
    [Fact]
    public void Each_bucket_holds_the_loudest_sample_of_its_span()
    {
        // 1000 Hz, mono: cada tramo de 10 ms son 10 muestras.
        var samples = new short[30];
        samples[3] = 16384;     // tramo 0: 0,5
        samples[12] = -32768;   // tramo 1: 1 (negativo: cuenta el valor absoluto)
        samples[29] = 8192;     // tramo 2: 0,25

        var waveform = Waveform.FromPcm(Pcm16(samples), sampleRate: 1000, channels: 1, bitsPerSample: 16, isFloat: false);

        Assert.Equal(10, waveform.BucketMs);
        Assert.Equal(3, waveform.Count);
        Assert.Equal(0.5f, waveform[0], 4);
        Assert.Equal(1f, waveform[1], 4);
        Assert.Equal(0.25f, waveform[2], 4);
    }

    [Fact]
    public void Stereo_takes_the_loudest_channel()
    {
        // Dos canales entrelazados: izquierda en silencio, derecha con un pico.
        var samples = new short[40];
        samples[2 * 15 + 1] = 16384;   // fotograma 15, canal derecho

        var waveform = Waveform.FromPcm(Pcm16(samples), sampleRate: 1000, channels: 2, bitsPerSample: 16, isFloat: false);

        Assert.Equal(2, waveform.Count);
        Assert.Equal(0f, waveform[0]);
        Assert.Equal(0.5f, waveform[1], 4);
    }

    [Fact]
    public void Buckets_do_not_drift_when_the_sample_rate_is_not_a_multiple_of_the_bucket()
    {
        // 22050 Hz: 220,5 muestras por tramo de 10 ms. Un pico a los 5 minutos exactos.
        const int sampleRate = 22050;
        var samples = new short[sampleRate * 301];
        samples[sampleRate * 300] = short.MaxValue;

        var waveform = Waveform.FromPcm(Pcm16(samples), sampleRate, channels: 1, bitsPerSample: 16, isFloat: false);

        Assert.Equal(30100, waveform.Count);
        Assert.True(waveform[30000] > 0.99f);
        Assert.Equal(0f, waveform[29999]);
        Assert.Equal(0f, waveform[30001]);
    }

    [Fact]
    public void Other_sample_formats_are_read_too()
    {
        // 8 bits sin signo: 128 es silencio, 255 casi el máximo.
        var eightBit = Waveform.FromPcm([128, 255, 128, 128], 400, 1, 8, false);
        Assert.Equal(127 / 128f, eightBit[0], 4);

        // 24 bits: 0x400000 es la mitad del máximo.
        var twentyFourBit = Waveform.FromPcm([0x00, 0x00, 0x40, 0x00, 0x00, 0xC0], 200, 1, 24, false);
        Assert.Equal(0.5f, twentyFourBit[0], 4);

        var thirtyTwoBit = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(thirtyTwoBit, int.MinValue);
        Assert.Equal(1f, Waveform.FromPcm(thirtyTwoBit, 200, 1, 32, false)[0], 4);

        var floating = new byte[8];
        BinaryPrimitives.WriteSingleLittleEndian(floating, -0.75f);
        BinaryPrimitives.WriteSingleLittleEndian(floating.AsSpan(4), 3f);   // por encima de 1: se recorta
        var floatWaveform = Waveform.FromPcm(floating, 100, 1, 32, true);
        Assert.Equal(0.75f, floatWaveform[0], 4);
        Assert.Equal(1f, floatWaveform[1], 4);
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(64, true)]
    [InlineData(16, true)]
    public void An_unsupported_format_gives_an_empty_waveform_instead_of_failing(int bitsPerSample, bool isFloat)
    {
        var waveform = Waveform.FromPcm(new byte[64], 1000, 1, bitsPerSample, isFloat);

        Assert.Equal(0, waveform.Count);
        Assert.Equal(0f, waveform.GetPeak(0, 1000));
    }

    [Fact]
    public void Empty_audio_gives_an_empty_waveform()
    {
        Assert.Equal(0, Waveform.FromPcm([], 44100, 2, 16, false).Count);
        Assert.Equal(0, Waveform.FromPcm(new byte[64], 0, 2, 16, false).Count);
    }

    [Fact]
    public void GetPeak_returns_the_maximum_of_the_buckets_a_span_touches()
    {
        var waveform = new Waveform([0.1f, 0.9f, 0.3f, 0.2f], bucketMs: 10);

        Assert.Equal(0.9f, waveform.GetPeak(0, 40));
        Assert.Equal(0.3f, waveform.GetPeak(20, 40));
        Assert.Equal(0.9f, waveform.GetPeak(12, 13));    // más corto que un tramo
        Assert.Equal(0.1f, waveform.GetPeak(-50, 5));
        Assert.Equal(0f, waveform.GetPeak(40, 80));      // después del audio
        Assert.Equal(0f, waveform.GetPeak(-80, -40));    // antes del audio
        Assert.Equal(0.2f, waveform.GetPeak(35, 900));
    }

    private static byte[] Pcm16(short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), samples[i]);

        return bytes;
    }
}
