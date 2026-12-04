namespace FurSing.Media.Tests;

/// <summary>Escribe WAV PCM de 16 bits con una onda seno, para probar la decodificación sin archivos externos.</summary>
public static class WavFile
{
    public static void Write(string path, int sampleRate, int channels, double seconds, double frequency = 440)
    {
        var frames = (int)(sampleRate * seconds);
        var dataBytes = frames * channels * 2;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * 2);
        writer.Write((short)(channels * 2));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);
        for (var frame = 0; frame < frames; frame++)
        {
            var value = (short)(Math.Sin(2 * Math.PI * frequency * frame / sampleRate) * 12000);
            for (var channel = 0; channel < channels; channel++)
                writer.Write(value);
        }
    }
}
