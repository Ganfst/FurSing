using System.Windows.Threading;

namespace FurSing.App.ViewModels;

/// <summary>
/// Entrega el avance en el hilo de la interfaz si se crea en él. En cualquier otro sitio (las pruebas, que tienen un contexto
/// propio) lo entrega en el acto, a diferencia de <see cref="Progress{T}"/>, que lo manda a otro hilo y haría las pruebas dependientes del azar.
/// </summary>
internal sealed class UiProgress<T> : IProgress<T>
{
    private readonly SynchronizationContext? _context =
        SynchronizationContext.Current is DispatcherSynchronizationContext ? SynchronizationContext.Current : null;
    private readonly Action<T> _handler;

    public UiProgress(Action<T> handler) => _handler = handler;

    public void Report(T value)
    {
        if (_context is null)
            _handler(value);
        else
            _context.Post(_ => _handler(value), null);
    }
}
