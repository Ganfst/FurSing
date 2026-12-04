using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;

namespace FurSing.Media.Background;

/// <summary>
/// Un proceso ffmpeg que decodifica el video desde un instante y un hilo que guarda sus fotogramas en una cola
/// pequeña. Cuando la cola se llena el hilo espera, y con él ffmpeg, así que no se decodifica de más.
/// </summary>
internal sealed class VideoFrameSession
{
    private const int Capacity = 4;
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly int _frameBytes;
    private readonly Queue<(long Index, byte[] Data)> _queue = [];
    private readonly Thread _reader;
    private bool _ended;
    private bool _stopped;

    private VideoFrameSession(Process process, int frameBytes, int startMs)
    {
        _process = process;
        _frameBytes = frameBytes;
        StartMs = startMs;
        ProcessId = process.Id;
        _reader = new Thread(Read) { IsBackground = true, Name = "FurSing video de fondo" };
    }

    /// <summary>Instante del video que corresponde al fotograma 0.</summary>
    public int StartMs { get; }

    public int ProcessId { get; }

    /// <summary>Bytes de un fotograma de los que entrega <see cref="Take"/>.</summary>
    public int FrameBytes => _frameBytes;

    /// <summary>Inicia ffmpeg sin ventana; <c>null</c> si no se puede arrancar.</summary>
    public static VideoFrameSession? Start(string ffmpegPath, IReadOnlyList<string> arguments, int frameBytes, int startMs)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = new System.Text.UTF8Encoding(false),
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            process.Dispose();
            return null;
        }

        var session = new VideoFrameSession(process, frameBytes, startMs);
        try
        {
            process.StandardInput.Close();
            // Sin leer la salida de error, ffmpeg se bloquearía al llenar su tubería.
            process.ErrorDataReceived += (_, _) => { };
            process.BeginErrorReadLine();
            TryLowerPriority(process);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            session.Stop();
            return null;
        }

        session._reader.Start();
        return session;
    }

    /// <summary>
    /// Entrega el fotograma <paramref name="index"/> descartando los anteriores. Con <paramref name="wait"/> espera
    /// hasta que llegue o el proceso termine; si no, espera como mucho <paramref name="maxWait"/>.
    /// El arreglo devuelto viene del <see cref="ArrayPool{T}"/>: quien lo recibe debe devolverlo con <see cref="Return"/>.
    /// </summary>
    public VideoFrameTake Take(long index, bool wait, TimeSpan maxWait, out byte[]? data)
    {
        data = null;
        var clock = Stopwatch.StartNew();
        lock (_queue)
        {
            while (true)
            {
                while (_queue.Count > 0 && _queue.Peek().Index < index)
                {
                    ArrayPool<byte>.Shared.Return(_queue.Dequeue().Data);
                    Monitor.PulseAll(_queue);
                }

                if (_queue.Count > 0 && _queue.Peek().Index == index)
                {
                    data = _queue.Dequeue().Data;
                    Monitor.PulseAll(_queue);
                    return VideoFrameTake.Frame;
                }

                if (_ended || _stopped)
                    return VideoFrameTake.Ended;

                if (wait)
                {
                    Monitor.Wait(_queue, 100);
                    continue;
                }

                var remaining = maxWait - clock.Elapsed;
                if (remaining <= TimeSpan.Zero)
                    return VideoFrameTake.NotReady;

                Monitor.Wait(_queue, remaining);
            }
        }
    }

    public static void Return(byte[] data) => ArrayPool<byte>.Shared.Return(data);

    /// <summary>Despierta a quien espera un fotograma para que vea que se está cerrando.</summary>
    public void Signal()
    {
        lock (_queue)
        {
            _stopped = true;
            Monitor.PulseAll(_queue);
        }
    }

    /// <summary>Mata el proceso, espera a que termine y libera todo.</summary>
    public void Stop()
    {
        Signal();
        try
        {
            _process.Kill(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Ya había terminado.
        }

        if (_reader.IsAlive)
            _reader.Join(StopTimeout);

        try
        {
            _process.WaitForExit(StopTimeout);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Nunca llegó a iniciarse del todo.
        }

        _process.Dispose();
        lock (_queue)
        {
            while (_queue.Count > 0)
                ArrayPool<byte>.Shared.Return(_queue.Dequeue().Data);
        }
    }

    private void Read()
    {
        try
        {
            var stream = _process.StandardOutput.BaseStream;
            for (long index = 0; ; index++)
            {
                var buffer = ArrayPool<byte>.Shared.Rent(_frameBytes);
                if (!ReadFrame(stream, buffer))
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                    return;
                }

                lock (_queue)
                {
                    while (_queue.Count >= Capacity && !_stopped)
                        Monitor.Wait(_queue);

                    if (_stopped)
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                        return;
                    }

                    _queue.Enqueue((index, buffer));
                    Monitor.PulseAll(_queue);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // El proceso murió o se cerró: se trata como el final del flujo.
        }
        finally
        {
            lock (_queue)
            {
                _ended = true;
                Monitor.PulseAll(_queue);
            }
        }
    }

    private bool ReadFrame(Stream stream, byte[] buffer)
    {
        var filled = 0;
        while (filled < _frameBytes)
        {
            var read = stream.Read(buffer, filled, _frameBytes - filled);
            if (read <= 0)
                return false;

            filled += read;
        }

        return true;
    }

    private static void TryLowerPriority(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            // Bajar la prioridad es opcional.
        }
    }
}
