using System.Runtime.InteropServices;

namespace FurSing.Media.Export;

/// <summary>
/// Impide que Windows suspenda el equipo mientras dura la exportación. Debe crearse y liberarse en
/// el mismo hilo (el estado de ejecución es por hilo).
/// </summary>
public sealed class SleepBlocker : IDisposable
{
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;

    private bool _disposed;

    public SleepBlocker()
    {
        SetThreadExecutionState(EsContinuous | EsSystemRequired);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SetThreadExecutionState(EsContinuous);
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
