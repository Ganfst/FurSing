namespace FurSing.App.ViewModels;

/// <summary>Estado de una canción de la carpeta que se transcribe.</summary>
public enum TranscriptionItemState
{
    Pending,
    Working,
    Done,
    Skipped,
    Failed,
    Cancelled,
}
