namespace FurSing.Media;

public sealed class PlaybackFailedEventArgs(Exception exception) : EventArgs
{
    public Exception Exception { get; } = exception;
}
