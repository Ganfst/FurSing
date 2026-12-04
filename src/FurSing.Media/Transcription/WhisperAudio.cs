using FurSing.Core.Transcription;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace FurSing.Media.Transcription;

/// <summary>Convierte una canción al único formato que se le da al programa: WAV de 16 kHz, mono y 16 bits.</summary>
internal static class WhisperAudio
{
    public const int SampleRate = 16000;
    private const int HeaderBytes = 44;

    /// <summary>El WAV completo en memoria (una canción de cinco minutos pesa unos 10 MB).</summary>
    /// <exception cref="TranscriptionException">El archivo no se puede leer o no tiene audio.</exception>
    public static byte[] Decode(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new MediaFoundationReader(path);
            ISampleProvider source = reader.ToSampleProvider();
            if (source.WaveFormat.Channels > 1)
                source = new Downmix(source);
            if (source.WaveFormat.SampleRate != SampleRate)
                source = new WdlResamplingSampleProvider(source, SampleRate);

            // Con la duración a mano el búfer no crece por duplicación (que llegaba a tener dos copias vivas a la vez); el segundo se
            // reserva solo por la diferencia con lo que de verdad salió.
            var estimated = (long)(reader.TotalTime.TotalSeconds + 1) * SampleRate * 2;
            var pcm = new MemoryStream((int)Math.Clamp(estimated, 0, int.MaxValue / 2));
            var samples = new float[SampleRate];
            var chunk = new byte[samples.Length * 2];
            int read;
            while ((read = source.Read(samples)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var i = 0; i < read; i++)
                {
                    var value = (short)Math.Clamp((int)MathF.Round(samples[i] * short.MaxValue), short.MinValue, short.MaxValue);
                    chunk[2 * i] = (byte)value;
                    chunk[2 * i + 1] = (byte)(value >> 8);
                }

                pcm.Write(chunk, 0, read * 2);
            }

            if (pcm.Length == 0)
                throw new TranscriptionException(TranscriptionFailure.AudioUnreadable, "El archivo no contiene audio.");

            return WithHeader(pcm);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidDataException or IOException
                                       or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            throw new TranscriptionException(TranscriptionFailure.AudioUnreadable, "No se pudo leer el archivo de audio.", ex.Message, ex);
        }
    }

    private static byte[] WithHeader(MemoryStream pcm)
    {
        var length = checked((int)pcm.Length);
        var wav = new byte[HeaderBytes + length];
        using (var writer = new BinaryWriter(new MemoryStream(wav, true)))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(length);
        }

        pcm.GetBuffer().AsSpan(0, length).CopyTo(wav.AsSpan(HeaderBytes));
        return wav;
    }

    /// <summary>Promedia todos los canales (el mezclador de NAudio solo conoce dos).</summary>
    private sealed class Downmix(ISampleProvider source) : ISampleProvider
    {
        private readonly int _channels = source.WaveFormat.Channels;
        private float[] _buffer = [];

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 1);

        public int Read(Span<float> buffer)
        {
            var needed = buffer.Length * _channels;
            if (_buffer.Length < needed)
                _buffer = new float[needed];

            var read = source.Read(_buffer.AsSpan(0, needed)) / _channels;
            for (var frame = 0; frame < read; frame++)
            {
                var sum = 0f;
                for (var channel = 0; channel < _channels; channel++)
                    sum += _buffer[frame * _channels + channel];
                buffer[frame] = sum / _channels;
            }

            return read;
        }
    }
}
